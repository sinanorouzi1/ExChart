using ExChart.Domain.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExChart.Infrastructure.Persistence.Configurations;

internal sealed class ImportJobConfiguration : IEntityTypeConfiguration<ImportJob>
{
    public void Configure(EntityTypeBuilder<ImportJob> builder)
    {
        builder.ToTable("import_jobs");
        builder.HasKey(j => j.Id);
        builder.Property(j => j.FileName).HasMaxLength(500).IsRequired();
        builder.Property(j => j.SheetName).HasMaxLength(200);
        builder.Property(j => j.IdempotencyKey).HasMaxLength(200);
        builder.Property(j => j.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.Property(j => j.ErrorMessage).HasMaxLength(2000);
        builder.HasIndex(j => new { j.OrganizationId, j.CreatedAt });
        builder.HasIndex(j => new { j.OrganizationId, j.Status, j.CreatedAt });
        builder.HasIndex(j => new { j.OrganizationId, j.IdempotencyKey })
            .IsUnique()
            .HasFilter("idempotency_key IS NOT NULL");
    }
}
