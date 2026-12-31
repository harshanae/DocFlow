using DocFlow.Domain.Abstractions;
using DocFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DocFlow.Infrastructure.Outbox
{
    public sealed class OutboxRelay(IServiceScopeFactory serviceScopeFactory, ILogger<OutboxRelay> logger) : BackgroundService
    {
        private const string PollSql = """
                        SELECT * FROM outbox_messages
                        WHERE "ProcessedAtUtc" IS NULL 
                        ORDER BY "OccurredAtUtc"
                        LIMIT 20
                        FOR UPDATE SKIP LOCKED
                    """;

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1));

            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                   await ProcessBatchAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    logger.LogError("Unexpected error in OutboxRelay loop. Error {Error}", ex.Message);
                }
            }
        }

        private async Task ProcessBatchAsync(CancellationToken ct)
        {
            using var scope = serviceScopeFactory.CreateScope();
            var bus = scope.ServiceProvider.GetRequiredService<IMessageBus>();
            var db  = scope.ServiceProvider.GetRequiredService<DocFlowDbContext>();

            var stratergy = db.Database.CreateExecutionStrategy();
            await stratergy.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);

                var batch = await db.OutboxMessages
                    .FromSqlRaw(PollSql)
                    .ToListAsync(ct);

                if (batch.Count == 0) return;

                foreach (var message in batch)
                {
                    try
                    {
                        await bus.PublishAsync(message.Id, message.Type, message.Payload, ct);
                        message.MarkProcessed();
                    }
                    catch (Exception ex)
                    {
                        logger.LogWarning(ex, "Failed to publish outbox message {MessageId}", message.Id);
                        message.RecordFailure(ex);
                    }
                }

                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            });
        }
    }
}