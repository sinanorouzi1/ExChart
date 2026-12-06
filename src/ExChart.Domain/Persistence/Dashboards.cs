namespace ExChart.Domain.Persistence;

public enum DashboardStatus
{
    Draft = 0,
    Published = 1,
}

/// <summary>Generated dashboard draft. Versioning and publishing arrive with the studio milestone.</summary>
public sealed class Dashboard : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid DatasetVersionId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Subtitle { get; set; } = string.Empty;

    public string? PrimaryTemporalDimensionKey { get; set; }

    public DashboardStatus Status { get; set; }

    public Guid CreatedByUserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public List<DashboardSectionEntity> Sections { get; set; } = [];

    public List<DashboardFilterEntity> Filters { get; set; } = [];

    public List<DashboardInsightEntity> Insights { get; set; } = [];
}

public sealed class DashboardSectionEntity : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid DashboardId { get; set; }

    public int Ordinal { get; set; }

    public string Title { get; set; } = string.Empty;

    public string? Description { get; set; }

    public List<DashboardWidgetEntity> Widgets { get; set; } = [];
}

public sealed class DashboardWidgetEntity : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid DashboardSectionId { get; set; }

    public int Ordinal { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Kind { get; set; } = string.Empty;

    public string? DimensionKey { get; set; }

    public string Rationale { get; set; } = string.Empty;

    public List<WidgetMetric> Metrics { get; set; } = [];
}

/// <summary>Ordered metric references for a widget. The order is the rendering order.</summary>
public sealed class WidgetMetric : ITenantEntity
{
    public Guid OrganizationId { get; set; }

    public Guid WidgetId { get; set; }

    public string MetricKey { get; set; } = string.Empty;

    public int Ordinal { get; set; }

    public DashboardWidgetEntity? Widget { get; set; }
}

public sealed class DashboardFilterEntity : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid DashboardId { get; set; }

    public int Ordinal { get; set; }

    public string Label { get; set; } = string.Empty;

    public string? DimensionKey { get; set; }

    public string? MetricKey { get; set; }

    public string Control { get; set; } = string.Empty;

    public bool IsGlobal { get; set; }
}

public sealed class DashboardInsightEntity : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid DashboardId { get; set; }

    public int Ordinal { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Detail { get; set; } = string.Empty;

    public string Severity { get; set; } = string.Empty;
}
