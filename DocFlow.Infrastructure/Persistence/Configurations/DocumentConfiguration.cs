using DocFlow.Domain.Documents;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System;
using System.Collections.Generic;
using System.Text;

namespace DocFlow.Infrastructure.Persistence.Configurations
{
    internal class DocumentConfiguration : IEntityTypeConfiguration<Document>
    {
        void IEntityTypeConfiguration<Document>.Configure(EntityTypeBuilder<Document> builder)
        {
            builder.ToTable("documents");
            builder.HasKey(d => d.Id);
            builder.Property(d  => d.TenantId).HasMaxLength(100); 
            builder.Property(d => d.FileName).HasMaxLength(255);
            builder.Property(d => d.ContentType).HasMaxLength(100);
            builder.Property(d => d.BlobName).HasMaxLength(500);
            builder.Property(d => d.ContentHashSha256).HasMaxLength(64);
            builder.Property(d => d.IdempotencyKey).HasMaxLength(128);
            builder.Property(d => d.Status).HasConversion<string>().HasMaxLength(32);

            builder.HasIndex(d => new { d.TenantId, d.ContentHashSha256 }).IsUnique();
            builder.HasIndex(d => new { d.TenantId, d.IdempotencyKey }).IsUnique().HasFilter("\"IdempotencyKey\" IS NOT NULL");
        }
    }
}
