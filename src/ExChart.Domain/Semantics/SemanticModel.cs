namespace ExChart.Domain.Semantics;

public enum AggregationType
{
    None = 0,
    Sum,
    Average,
    Median,
    Min,
    Max,
    Count,
    DistinctCount,
}

/// <summary>
/// A metric is a validated, explainable aggregation over one dataset column.
/// Calculated metrics carry a structured expression rather than an opaque string.
/// </summary>
public sealed record MetricDefinition(
    string Id,
    string Name,
    string Description,
    AggregationType Aggregation,
    string? SourceColumn,
    string? Unit,
    string Format,
    double Confidence,
    string Rationale,
    MetricExpression? Expression = null)
{
    public bool IsCalculated => Expression is not null;
}

/// <summary>
/// Structured arithmetic over already-validated metrics. Never SQL, never free text.
/// </summary>
public sealed record MetricExpression(
    MetricExpressionOperator Operator,
    string LeftMetricId,
    string? RightMetricId,
    decimal? Constant);

public enum MetricExpressionOperator
{
    Add = 0,
    Subtract,
    Multiply,
    Divide,
}

public enum DimensionKind
{
    Categorical = 0,
    Temporal,
    Geographic,
    Identifier,
}

public sealed record DimensionDefinition(
    string Id,
    string Name,
    string Column,
    DimensionKind Kind,
    long Cardinality,
    double Confidence,
    string Rationale);

public sealed record SemanticModel(
    string DatasetId,
    IReadOnlyList<MetricDefinition> Metrics,
    IReadOnlyList<DimensionDefinition> Dimensions,
    DateTimeOffset GeneratedAt);
