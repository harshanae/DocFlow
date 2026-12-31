using DocFlow.Domain.Abstractions;
using DocFlow.Domain.Documents;
using DocFlow.Domain.Outbox;
using Microsoft.EntityFrameworkCore;

namespace DocFlow.Infrastructure.Persistence;

public sealed class DocFlowDbContext (
    DbContextOptions<DocFlowDbContext> options,
    ITenantContext tenantContext): DbContext(options)
{
    private readonly ITenantContext _tenantContext = tenantContext;
    public DbSet<Document> Documents => Set<Document>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();
    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(DocFlowDbContext).Assembly);

        modelBuilder.Entity<Document>()
            .HasQueryFilter(d => d.TenantId == _tenantContext.TenantId);
    }
}