using ExChart.Domain.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ExChart.Infrastructure.Persistence.Configurations;

internal sealed class DashboardConfiguration : IEntityTypeConfiguration<Dashboard>
{
    public void Configure(EntityTypeBuilder<Dashboard> builder)
    {
        builder.ToTable("dashboards");
        builder.HasKey(d => d.Id);
        builder.Property(d => d.Title).HasMaxLength(200).IsRequired();
        builder.Property(d => d.Subtitle).HasMaxLength(1000).IsRequired();
        builder.Property(d => d.PrimaryTemporalDimensionKey).HasMaxLength(200);
        builder.Property(d => d.Status).HasConversion<string>().HasMaxLength(20).IsRequired();
        builder.HasMany(d => d.Sections)
            .WithOne()
            .HasForeignKey(s => s.DashboardId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(d => d.Filters)
            .WithOne()
            .HasForeignKey(f => f.DashboardId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasMany(d => d.Insights)
            .WithOne()
            .HasForeignKey(i => i.DashboardId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(d => new { d.OrganizationId, d.CreatedAt });
    }
}

internal sealed class DashboardSectionConfiguration : IEntityTypeConfiguration<DashboardSectionEntity>
{
    public void Configure(EntityTypeBuilder<DashboardSectionEntity> builder)
    {
        builder.ToTable("dashboard_sections");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Title).HasMaxLength(200).IsRequired();
        builder.Property(s => s.Description).HasMaxLength(1000);
        builder.HasMany(s => s.Widgets)
            .WithOne()
            .HasForeignKey(w => w.DashboardSectionId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(s => new { s.DashboardId, s.Ordinal }).IsUnique();
    }
}

internal sealed class DashboardWidgetConfiguration : IEntityTypeConfiguration<DashboardWidgetEntity>
{
    public void Configure(EntityTypeBuilder<DashboardWidgetEntity> builder)
    {
        builder.ToTable("dashboard_widgets");
        builder.HasKey(w => w.Id);
        builder.Property(w => w.Title).HasMaxLength(200).IsRequired();
        builder.Property(w => w.Kind).HasMaxLength(40).IsRequired();
        builder.Property(w => w.DimensionKey).HasMaxLength(200);
        builder.Property(w => w.Rationale).HasMaxLength(2000).IsRequired();
        builder.HasMany(w => w.Metrics)
            .WithOne(m => m.Widget)
            .HasForeignKey(m => m.WidgetId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(w => new { w.DashboardSectionId, w.Ordinal }).IsUnique();
    }
}

internal sealed class WidgetMetricConfiguration : IEntityTypeConfiguration<WidgetMetric>
{
    public void Configure(EntityTypeBuilder<WidgetMetric> builder)
    {
        builder.ToTable("widget_metrics");
        builder.HasKey(m => new { m.WidgetId, m.MetricKey });
        builder.Property(m => m.MetricKey).HasMaxLength(200);
    }
}

internal sealed class DashboardFilterConfiguration : IEntityTypeConfiguration<DashboardFilterEntity>
{
    public void Configure(EntityTypeBuilder<DashboardFilterEntity> builder)
    {
        builder.ToTable("dashboard_filters");
        builder.HasKey(f => f.Id);
        builder.Property(f => f.Label).HasMaxLength(200).IsRequired();
        builder.Property(f => f.DimensionKey).HasMaxLength(200);
        builder.Property(f => f.MetricKey).HasMaxLength(200);
        builder.Property(f => f.Control).HasMaxLength(40).IsRequired();
        builder.HasIndex(f => new { f.DashboardId, f.Ordinal }).IsUnique();
    }
}

internal sealed class DashboardInsightConfiguration : IEntityTypeConfiguration<DashboardInsightEntity>
{
    public void Configure(EntityTypeBuilder<DashboardInsightEntity> builder)
    {
        builder.ToTable("dashboard_insights");
        builder.HasKey(i => i.Id);
        builder.Property(i => i.Title).HasMaxLength(200).IsRequired();
        builder.Property(i => i.Detail).HasMaxLength(2000).IsRequired();
        builder.Property(i => i.Severity).HasMaxLength(20).IsRequired();
        builder.HasIndex(i => new { i.DashboardId, i.Ordinal }).IsUnique();
    }
}
