namespace ExChart.Domain.Persistence;

public sealed class Dataset : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string SourceFileName { get; set; } = string.Empty;

    public Guid CreatedByUserId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }

    public List<DatasetVersion> Versions { get; set; } = [];
}

/// <summary>
/// An immutable snapshot of one analysed workbook sheet. Re-importing creates a new version so a
/// dashboard always points at the exact numbers it was generated from.
/// </summary>
public sealed class DatasetVersion : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid DatasetId { get; set; }

    public int VersionNumber { get; set; }

    public string SheetName { get; set; } = string.Empty;

    public int RowCount { get; set; }

    public int ColumnCount { get; set; }

    public long DuplicateRowCount { get; set; }

    public int QualityScore { get; set; }

    public List<string> QualityMethodology { get; set; } = [];

    public DateTimeOffset CreatedAt { get; set; }

    public Dataset? Dataset { get; set; }

    public List<DatasetColumn> Columns { get; set; } = [];

    public List<QualityIssue> QualityIssues { get; set; } = [];

    public List<Metric> Metrics { get; set; } = [];

    public List<Dimension> Dimensions { get; set; } = [];
}

public sealed class DatasetColumn : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid DatasetVersionId { get; set; }

    public int Ordinal { get; set; }

    public string Name { get; set; } = string.Empty;

    public string DataType { get; set; } = string.Empty;

    public string SemanticType { get; set; } = string.Empty;

    public long NonNullCount { get; set; }

    public long NullCount { get; set; }

    public long DistinctCount { get; set; }

    public decimal? MinValue { get; set; }

    public decimal? MaxValue { get; set; }

    public decimal? SumValue { get; set; }

    public double? Mean { get; set; }

    public double? Median { get; set; }

    public double? StandardDeviation { get; set; }

    public double? P25 { get; set; }

    public double? P75 { get; set; }

    public long? OutlierCount { get; set; }

    public DateTimeOffset? EarliestDate { get; set; }

    public DateTimeOffset? LatestDate { get; set; }

    public int? DistinctDays { get; set; }

    public int? SpanDays { get; set; }

    public double TypeConfidence { get; set; }

    public List<string> SampleValues { get; set; } = [];

    public DatasetVersion? DatasetVersion { get; set; }

    public List<ColumnTopValue> TopValues { get; set; } = [];
}

public sealed class ColumnTopValue : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid DatasetColumnId { get; set; }

    public int Ordinal { get; set; }

    public string Value { get; set; } = string.Empty;

    public long Count { get; set; }

    public double Share { get; set; }
}

public sealed class QualityIssue : ITenantEntity
{
    public Guid Id { get; set; }

    public Guid OrganizationId { get; set; }

    public Guid DatasetVersionId { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Severity { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    public string? ColumnName { get; set; }
}
