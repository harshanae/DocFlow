extern alias WorkerApp;

using System.Text;
using System.Text.Json;
using Azure.Storage.Blobs;
using DocFlow.Domain.Abstractions;
using DocFlow.Domain.Documents;
using DocFlow.Infrastructure.Extraction;
using DocFlow.Infrastructure.Messaging;
using DocFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using RabbitMQ.Client;

namespace DocFlow.IntegrationTests;

[Collection(DocFlowTestCollection.Name)]
public sealed class ReliabilityTests(DocFlowTestFixture fixture)
{
    private const string DlqName = "docflow.documents.dlq";

    private IHost BuildWorkerHost()
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Services.AddScoped<WorkerApp::DocFlow_Worker.Tenant.WorkerTenantContext>();
        builder.Services.AddScoped<ITenantContext>(sp =>
            sp.GetRequiredService<WorkerApp::DocFlow_Worker.Tenant.WorkerTenantContext>());

        builder.Services.AddDbContext<DocFlowDbContext>(options =>
            options.UseNpgsql(fixture.Postgres.GetConnectionString()));

        builder.Services.AddSingleton(_ => new BlobServiceClient(fixture.Azurite.GetConnectionString()));
        builder.Services.AddSingleton<IConnection>(_ =>
        {
            var factory = new ConnectionFactory { Uri = new Uri(fixture.RabbitMq.GetConnectionString()) };
            return factory.CreateConnectionAsync().GetAwaiter().GetResult();
        });
        builder.Services.AddScoped<IExtractor, MockExtractor>();
        builder.Services.AddHostedService<WorkerApp::DocFlow_Worker.Worker>();

        return builder.Build();
    }

    private static async Task PublishRawAsync(IConnection connection, Guid messageId, string payload)
    {
        await using var channel = await connection.CreateChannelAsync();
        await channel.QueueDeclareAsync(
            queue: RabbitMqMessageBus.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false);

        var props = new BasicProperties
        {
            MessageId = messageId.ToString(),
            Type = "DocumentUploaded",
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent
        };

        await channel.BasicPublishAsync(
            exchange: string.Empty,
            routingKey: RabbitMqMessageBus.QueueName,
            mandatory: true,
            basicProperties: props,
            body: Encoding.UTF8.GetBytes(payload));
    }

    [Fact]
    public async Task DuplicateMessageDelivery_IsProcessedExactlyOnce()
    {
        // Arrange: seed blob + Document directly (no outbox row, so OutboxRelay won't race this test)
        var tenantId = $"tenant-{Guid.NewGuid():N}";
        var blobName = $"{tenantId}/{Guid.NewGuid()}/invoice.pdf";
        var pdfBytes = Encoding.UTF8.GetBytes($"%PDF-1.4\n{Guid.NewGuid()}");

        var blobServiceClient = new BlobServiceClient(fixture.Azurite.GetConnectionString());
        var container = blobServiceClient.GetBlobContainerClient("invoices");
        await container.CreateIfNotExistsAsync();
        await container.GetBlobClient(blobName).UploadAsync(BinaryData.FromBytes(pdfBytes));

        var doc = Document.Create(
            tenantId: tenantId,
            fileName: "invoice.pdf",
            contentType: "application/pdf",
            sizeBytes: pdfBytes.Length,
            blobName: blobName,
            contentHashSha256: Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(pdfBytes)));

        using (var seedScope = fixture.Factory.Services.CreateScope())
        {
            var seedDb = seedScope.ServiceProvider.GetRequiredService<DocFlowDbContext>();
            seedDb.Documents.Add(doc);
            await seedDb.SaveChangesAsync();
        }

        var messageId = Guid.CreateVersion7();
        var payload = JsonSerializer.Serialize(new
        {
            doc.Id,
            doc.TenantId,
            doc.BlobName,
            doc.ContentType
        });

        var factory = new ConnectionFactory { Uri = new Uri(fixture.RabbitMq.GetConnectionString()) };
        await using var connection = await factory.CreateConnectionAsync();

        // Publish the exact same MessageId TWICE (simulating at-least-once redelivery)
        await PublishRawAsync(connection, messageId, payload);
        await PublishRawAsync(connection, messageId, payload);

        using var workerHost = BuildWorkerHost();
        await workerHost.StartAsync();

        try
        {
            // Wait until the document is Extracted and both messages have been drained
            await using var checkChannel = await connection.CreateChannelAsync();
            var deadline = DateTime.UtcNow.AddSeconds(15);

            Document? updated = null;
            uint remainingMessages = uint.MaxValue;

            while (DateTime.UtcNow < deadline)
            {
                using var checkScope = fixture.Factory.Services.CreateScope();
                var db = checkScope.ServiceProvider.GetRequiredService<DocFlowDbContext>();
                updated = await db.Documents.IgnoreQueryFilters().AsNoTracking()
                    .FirstOrDefaultAsync(d => d.Id == doc.Id);

                remainingMessages = await checkChannel.MessageCountAsync(RabbitMqMessageBus.QueueName);

                if (updated?.Status == DocumentStatus.Extracted && remainingMessages == 0)
                    break;

                await Task.Delay(250);
            }

            Assert.NotNull(updated);
            Assert.Equal(DocumentStatus.Extracted, updated.Status);
            Assert.Equal(0u, remainingMessages);

            // Assert idempotency: processed_messages has EXACTLY 1 row for this MessageId
            using var assertScope = fixture.Factory.Services.CreateScope();
            var assertDb = assertScope.ServiceProvider.GetRequiredService<DocFlowDbContext>();
            var processedCount = await assertDb.ProcessedMessages
                .CountAsync(p => p.Id == messageId);

            Assert.Equal(1, processedCount);
        }
        finally
        {
            await workerHost.StopAsync();
        }
    }

    [Fact]
    public async Task PoisonMessage_MovesToDlqAfterMaxRetries()
    {
        var poisonMessageId = Guid.CreateVersion7();
        var factory = new ConnectionFactory { Uri = new Uri(fixture.RabbitMq.GetConnectionString()) };
        await using var connection = await factory.CreateConnectionAsync();

        await PublishRawAsync(connection, poisonMessageId, "{ not valid json");

        using var workerHost = BuildWorkerHost();
        await workerHost.StartAsync();

        try
        {
            await using var dlqChannel = await connection.CreateChannelAsync();
            await dlqChannel.QueueDeclareAsync(DlqName, durable: true, exclusive: false, autoDelete: false);

            var deadline = DateTime.UtcNow.AddSeconds(15);
            BasicGetResult? dlqMessage = null;

            while (DateTime.UtcNow < deadline)
            {
                var candidate = await dlqChannel.BasicGetAsync(DlqName, autoAck: true);
                if (candidate is not null && candidate.BasicProperties.MessageId == poisonMessageId.ToString())
                {
                    dlqMessage = candidate;
                    break;
                }

                await Task.Delay(250);
            }

            Assert.NotNull(dlqMessage);
            Assert.True(dlqMessage.BasicProperties.Headers?.ContainsKey("x-error-reason") == true);
            Assert.Equal(3, Convert.ToInt32(dlqMessage.BasicProperties.Headers!["x-retry-count"]));
        }
        finally
        {
            await workerHost.StopAsync();
        }
    }
}
