namespace ExChart.Domain.Persistence;

public enum DashboardStatus
{
    Draft = 0,
    Published = 1,
}

/// <summary>
/// A dashboard over one immutable dataset version. <see cref="VersionNumber"/> counts edits: every
/// accepted mutation writes a <see cref="DashboardRevision"/> snapshot and increments it, so the
/// published artefact can always be traced back to an exact document.
/// </summary>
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

    public int VersionNumber { get; set; } = 1;

    public DateTimeOffset? UpdatedAt { get; set; }

    public Guid? UpdatedByUserId { get; set; }

    public DateTimeOffset? PublishedAt { get; set; }

    public Guid? PublishedByUserId { get; set; }

    public List<DashboardSectionEntity> Sections { get; set; } = [];

    public List<DashboardFilterEntity> Filters { get; set; } = [];

    public List<DashboardInsightEntity> Insights { get; set; } = [];

    public List<DashboardRevision> Revisions { get; set; } = [];
}

/// <summary>
/// Immutable snapshot of a dashboard document at one version. Stored as JSONB so a later restore or
/// audit does not depend on the current relational rows.
/// </summary>
public sealed class DashboardRevision : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid DashboardId { get; set; }

    public int VersionNumber { get; set; }

    /// <summary>JSON document produced from the dashboard at this version.</summary>
    public string Snapshot { get; set; } = string.Empty;

    public bool IsPublished { get; set; }

    public Guid CreatedByUserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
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

    public List<WidgetDataPointEntity> Values { get; set; } = [];
}

/// <summary>A computed value for one widget, stored with the dataset version it came from.</summary>
public sealed class WidgetDataPointEntity : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid WidgetId { get; set; }

    public string MetricKey { get; set; } = string.Empty;

    /// <summary>Category label or month label; null for a whole-dataset KPI.</summary>
    public string? DimensionValue { get; set; }

    public DateTimeOffset? PeriodStart { get; set; }

    public decimal Value { get; set; }

    public long RecordCount { get; set; }

    public int Ordinal { get; set; }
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
