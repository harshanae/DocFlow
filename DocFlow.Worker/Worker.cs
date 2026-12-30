using Azure.Storage.Blobs;
using DocFlow.Domain.Abstractions;
using DocFlow.Domain.Extraction;
using DocFlow.Domain.Outbox;
using DocFlow.Infrastructure.Messaging;
using DocFlow.Infrastructure.Persistence;
using DocFlow_Worker.Tenant;
using Microsoft.EntityFrameworkCore;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;
using System.Reflection.PortableExecutable;
using System.Text.Json;

namespace DocFlow_Worker;

public class Worker(
    IConnection connection,
    BlobServiceClient blobServiceClient,
    IServiceScopeFactory serviceScopeFactory,
    ILogger<Worker> logger) : BackgroundService
{
    private const string DlqName = "docflow.documents.dlq";
    private const int MaxRetries = 3;
    private sealed record DocumentUploadedPayload(Guid Id, string TenantId, string BlobName, string ContentType);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using var channel = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
        await channel.QueueDeclareAsync(
            queue: RabbitMqMessageBus.QueueName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: stoppingToken
        );

        await channel.QueueDeclareAsync(
            queue: DlqName,
            durable: true,
            exclusive: false,
            autoDelete: false,
            cancellationToken: stoppingToken
        );

        await channel.BasicQosAsync(
            prefetchSize: 0,
            prefetchCount: 1,
            global: false,
            cancellationToken: stoppingToken
        );

        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, ea) => await HandleMessageAsync(channel, ea, stoppingToken);

        await channel.BasicConsumeAsync(
            queue: RabbitMqMessageBus.QueueName,
            autoAck: false,
            consumer: consumer,
            cancellationToken: stoppingToken
        );

        try
        {
            await Task.Delay(Timeout.Infinite, stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {

        }
    }

    private async Task HandleMessageAsync(IChannel channel, BasicDeliverEventArgs ea, CancellationToken stoppingToken)
    {
        try
        {
            var messageId = Guid.Parse(ea.BasicProperties.MessageId!);
            var payload = JsonSerializer.Deserialize<DocumentUploadedPayload>(ea.Body.Span);

            if (payload is null || string.IsNullOrWhiteSpace(payload.TenantId))
                throw new InvalidOperationException("Invalid message payload.");

            using var scope = serviceScopeFactory.CreateScope();
            var tenantContext = scope.ServiceProvider.GetRequiredService<WorkerTenantContext>();
            tenantContext.SetTenant(payload?.TenantId);

            var db = scope.ServiceProvider.GetRequiredService<DocFlowDbContext>();
            var extractor = scope.ServiceProvider.GetRequiredService<IExtractor>();

            var executionStrategy = db.Database.CreateExecutionStrategy();

            await executionStrategy.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(stoppingToken);

                if (await db.ProcessedMessages.AnyAsync(p => p.Id == messageId && p.ConsumerName == nameof(Worker), stoppingToken))
                {
                    logger.LogInformation("Skipping duplicate message {MessageId}", messageId);
                    return;
                }

                var document = await db.Documents.FirstOrDefaultAsync(d => d.Id == payload.Id, stoppingToken);

                if (document is null)
                {
                    logger.LogWarning("No document found for document id: {DocumentId}", payload.Id);
                    return;
                }

                document.MarkExtracting();

                var blobClient = blobServiceClient.GetBlobContainerClient("invoices").GetBlobClient(payload.BlobName);
                await using var stream = await blobClient.OpenReadAsync(cancellationToken: stoppingToken);
                var extracted = await extractor.ExtractAsync(stream, payload.ContentType, stoppingToken);


                var errors = InvoiceValidator.Validate(extracted);
                if (errors.Count == 0) document.MarkExtracted();
                else document.MarkNeedsReview(string.Join(";", errors));

                db.ProcessedMessages.Add(new ProcessedMessage(messageId, nameof(Worker), DateTimeOffset.UtcNow));

                await db.SaveChangesAsync(cancellationToken: stoppingToken);
                await tx.CommitAsync(cancellationToken: stoppingToken);
            });

            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
        }
        catch (Exception ex)
        {
            var retryCount = 0;

            if (ea.BasicProperties.Headers?.TryGetValue("x-retry-count", out var raw) == true && raw is not null)
                retryCount = Convert.ToInt32(raw);

            var headers = new Dictionary<string, object?>(ea.BasicProperties.Headers ?? new Dictionary<string, object?>());

            if (retryCount < MaxRetries)
            {
                headers["x-retry-count"] = retryCount + 1;

                var props = new BasicProperties(ea.BasicProperties) { Headers = headers, DeliveryMode = DeliveryModes.Persistent };
                await channel.BasicPublishAsync(ea.Exchange, RabbitMqMessageBus.QueueName, mandatory: true, props, ea.Body, stoppingToken);
            }
            else
            {
                headers["x-error-reason"] = ex.Message;
                var props = new BasicProperties(ea.BasicProperties) { Headers = headers, DeliveryMode = DeliveryModes.Persistent };
                await channel.BasicPublishAsync(string.Empty, DlqName, mandatory: true, props, ea.Body, stoppingToken);
            }

            await channel.BasicAckAsync(ea.DeliveryTag, multiple: false, cancellationToken: stoppingToken);
        }
    }
}