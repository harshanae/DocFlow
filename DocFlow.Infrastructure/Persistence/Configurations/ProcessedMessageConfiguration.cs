using DocFlow.Domain.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace DocFlow.Infrastructure.Persistence.Configurations
{
    public class ProcessedMessageConfiguration : IEntityTypeConfiguration<ProcessedMessage>
    {
        public void Configure(EntityTypeBuilder<ProcessedMessage> builder)
        {
            builder.ToTable("processed_messages");
            builder.HasKey(x => new { x.Id, x.ConsumerName });
            builder.Property(x => x.ConsumerName).HasMaxLength(100);
        }
    }
}
