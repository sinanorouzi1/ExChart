namespace ExChart.Domain.Persistence;

/// <summary>Validated metric persisted with the dataset version it was derived from.</summary>
public sealed class Metric : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid DatasetVersionId { get; set; }

    /// <summary>Stable key within the version, e.g. "metric:revenue:sum". Widgets reference this.</summary>
    public string MetricKey { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Aggregation { get; set; } = string.Empty;

    public string? SourceColumn { get; set; }

    public string? Unit { get; set; }

    public string Format { get; set; } = string.Empty;

    public double Confidence { get; set; }

    public string Rationale { get; set; } = string.Empty;

    /// <summary>Structured expression for calculated metrics; null for direct aggregations.</summary>
    public string? ExpressionOperator { get; set; }

    public string? ExpressionLeftMetricKey { get; set; }

    public string? ExpressionRightMetricKey { get; set; }

    public decimal? ExpressionConstant { get; set; }
}

public sealed class Dimension : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid DatasetVersionId { get; set; }

    public string DimensionKey { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string Column { get; set; } = string.Empty;

    public string Kind { get; set; } = string.Empty;

    public long Cardinality { get; set; }

    public double Confidence { get; set; }

    public string Rationale { get; set; } = string.Empty;
}
