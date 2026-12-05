namespace ExChart.Domain.Data;

public sealed record TopValue(string Value, long Count, double Share);

public sealed record NumericSummary(
    long Count,
    decimal? Min,
    decimal? Max,
    double? Mean,
    double? Median,
    double? StandardDeviation,
    double? P25,
    double? P75,
    decimal? Sum,
    long OutlierCount);

public sealed record TemporalSummary(
    DateTimeOffset? Earliest,
    DateTimeOffset? Latest,
    int DistinctDays,
    int? SpanDays);

public sealed record ColumnProfile(
    string Name,
    int Index,
    ColumnDataType DataType,
    ColumnSemanticType SemanticType,
    long NonNullCount,
    long NullCount,
    long DistinctCount,
    IReadOnlyList<TopValue> TopValues,
    NumericSummary? Numeric,
    TemporalSummary? Temporal,
    IReadOnlyList<string> SampleValues,
    double TypeConfidence)
{
    public long TotalCount => NonNullCount + NullCount;

    public double NullPercent => TotalCount == 0 ? 0 : (double)NullCount / TotalCount;

    public double DistinctPercent => NonNullCount == 0 ? 0 : (double)DistinctCount / NonNullCount;

    /// <summary>A measure is a numeric column that can be aggregated meaningfully.</summary>
    public bool IsMeasure =>
        DataType is ColumnDataType.Integer or ColumnDataType.Decimal &&
        SemanticType is not ColumnSemanticType.Identifier;
}

public enum QualitySeverity
{
    Info = 0,
    Warning = 1,
    Error = 2,
}

public sealed record DataQualityIssue(string Code, QualitySeverity Severity, string Message, string? ColumnName = null);

/// <summary>
/// Composite data quality score. The methodology is fixed and disclosed so the number is explainable:
/// start at 100, subtract measured penalties, clamp to 0.
/// </summary>
public sealed record DataQualityScore(int Score, IReadOnlyList<string> Methodology);

public sealed record DatasetProfile(
    string SheetName,
    long RowCount,
    int ColumnCount,
    long DuplicateRowCount,
    IReadOnlyList<ColumnProfile> Columns,
    IReadOnlyList<DataQualityIssue> Issues,
    DataQualityScore Quality)
{
    public ColumnProfile? FindColumn(string name) =>
        Columns.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
}
