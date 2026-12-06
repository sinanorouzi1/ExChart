using ExChart.Domain.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExChart.Infrastructure.Persistence.Configurations;

internal sealed class DatasetConfiguration : IEntityTypeConfiguration<Dataset>
{
    public void Configure(EntityTypeBuilder<Dataset> builder)
    {
        builder.ToTable("datasets");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Name).HasMaxLength(200).IsRequired();
        builder.Property(d => d.SourceFileName).HasMaxLength(500).IsRequired();
        builder.HasMany(d => d.Versions)
            .WithOne(v => v.Dataset)
            .HasForeignKey(v => v.DatasetId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(d => new { d.OrganizationId, d.UpdatedAt });
    }
}

internal sealed class DatasetVersionConfiguration : IEntityTypeConfiguration<DatasetVersion>
{
    public void Configure(EntityTypeBuilder<DatasetVersion> builder)
    {
        builder.ToTable("dataset_versions");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.SheetName).HasMaxLength(200).IsRequired();
        builder.Property(v => v.QualityMethodology).HasColumnType("text[]").IsRequired();
        builder.HasMany(v => v.Columns)
            .WithOne(c => c.DatasetVersion)
            .HasForeignKey(c => c.DatasetVersionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(v => v.QualityIssues)
            .WithOne()
            .HasForeignKey(i => i.DatasetVersionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(v => v.Metrics)
            .WithOne()
            .HasForeignKey(m => m.DatasetVersionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(v => v.Dimensions)
            .WithOne()
            .HasForeignKey(d => d.DatasetVersionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(v => new { v.DatasetId, v.VersionNumber }).IsUnique();
        builder.HasIndex(v => v.OrganizationId);
    }
}

internal sealed class DatasetColumnConfiguration : IEntityTypeConfiguration<DatasetColumn>
{
    public void Configure(EntityTypeBuilder<DatasetColumn> builder)
    {
        builder.ToTable("dataset_columns");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Name).HasMaxLength(200).IsRequired();
        builder.Property(c => c.DataType).HasMaxLength(40).IsRequired();
        builder.Property(c => c.SemanticType).HasMaxLength(40).IsRequired();
        builder.Property(c => c.MinValue).HasPrecision(19, 4);
        builder.Property(c => c.MaxValue).HasPrecision(19, 4);
        builder.Property(c => c.SumValue).HasPrecision(19, 4);
        builder.Property(c => c.SampleValues).HasColumnType("text[]").IsRequired();
        builder.HasMany(c => c.TopValues)
            .WithOne()
            .HasForeignKey(t => t.DatasetColumnId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(c => new { c.DatasetVersionId, c.Ordinal }).IsUnique();
    }
}

internal sealed class ColumnTopValueConfiguration : IEntityTypeConfiguration<ColumnTopValue>
{
    public void Configure(EntityTypeBuilder<ColumnTopValue> builder)
    {
        builder.ToTable("column_top_values");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Value).HasMaxLength(1000).IsRequired();
        builder.HasIndex(t => new { t.DatasetColumnId, t.Ordinal }).IsUnique();
    }
}

internal sealed class QualityIssueConfiguration : IEntityTypeConfiguration<QualityIssue>
{
    public void Configure(EntityTypeBuilder<QualityIssue> builder)
    {
        builder.ToTable("quality_issues");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Code).HasMaxLength(60).IsRequired();
        builder.Property(i => i.Severity).HasMaxLength(20).IsRequired();
        builder.Property(i => i.Message).HasMaxLength(2000).IsRequired();
        builder.Property(i => i.ColumnName).HasMaxLength(200);
        builder.HasIndex(i => i.DatasetVersionId);
    }
}

internal sealed class MetricConfiguration : IEntityTypeConfiguration<Metric>
{
    public void Configure(EntityTypeBuilder<Metric> builder)
    {
        builder.ToTable("metrics");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.MetricKey).HasMaxLength(200).IsRequired();
        builder.Property(m => m.Name).HasMaxLength(200).IsRequired();
        builder.Property(m => m.Description).HasMaxLength(2000).IsRequired();
        builder.Property(m => m.Aggregation).HasMaxLength(40).IsRequired();
        builder.Property(m => m.SourceColumn).HasMaxLength(200);
        builder.Property(m => m.Unit).HasMaxLength(40);
        builder.Property(m => m.Format).HasMaxLength(40).IsRequired();
        builder.Property(m => m.Rationale).HasMaxLength(2000).IsRequired();
        builder.Property(m => m.ExpressionOperator).HasMaxLength(20);
        builder.Property(m => m.ExpressionLeftMetricKey).HasMaxLength(200);
        builder.Property(m => m.ExpressionRightMetricKey).HasMaxLength(200);
        builder.Property(m => m.ExpressionConstant).HasPrecision(19, 4);
        builder.HasIndex(m => new { m.DatasetVersionId, m.MetricKey }).IsUnique();
    }
}

internal sealed class DimensionConfiguration : IEntityTypeConfiguration<Dimension>
{
    public void Configure(EntityTypeBuilder<Dimension> builder)
    {
        builder.ToTable("dimensions");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.DimensionKey).HasMaxLength(200).IsRequired();
        builder.Property(d => d.Name).HasMaxLength(200).IsRequired();
        builder.Property(d => d.Column).HasMaxLength(200).IsRequired();
        builder.Property(d => d.Kind).HasMaxLength(40).IsRequired();
        builder.Property(d => d.Rationale).HasMaxLength(2000).IsRequired();
        builder.HasIndex(d => new { d.DatasetVersionId, d.DimensionKey }).IsUnique();
    }
}
