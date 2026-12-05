namespace ExChart.Domain.Data;

/// <summary>Physical storage type inferred for a column, independent of business meaning.</summary>
public enum ColumnDataType
{
    Unknown = 0,
    Text,
    Integer,
    Decimal,
    Boolean,
    Date,
    DateTime,
}

/// <summary>Business meaning layered on top of the physical type by the semantic engine.</summary>
public enum ColumnSemanticType
{
    None = 0,
    Identifier,
    Currency,
    Percentage,
    Quantity,
    Temporal,
    Geographic,
    Categorical,
}

/// <summary>Explains what the reported confidence of an inference actually measures.</summary>
public sealed record InferenceDetail(string Method, double Confidence, IReadOnlyList<string> Reasons);
