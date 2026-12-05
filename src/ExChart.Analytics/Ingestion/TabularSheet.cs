namespace ExChart.Analytics.Ingestion;

/// <summary>Raw, untyped worksheet rows as read from the source file. Never mutated after construction.</summary>
public sealed record TabularSheet(string Name, IReadOnlyList<object?[]> Rows);

public sealed class IngestionException(string message) : Exception(message);
