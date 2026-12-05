using ExChart.Analytics.Profiling;
using ExChart.Domain.Data;
using ExChart.Domain.Semantics;

namespace ExChart.Analytics.Semantics;

/// <summary>
/// Selects usable grouping dimensions. High-cardinality attributes are excluded because grouping by
/// them produces unreadable charts and counts that look like identifiers.
/// </summary>
public static class DimensionDetector
{
    private const int MaxDimensions = 6;
    private const long MaxCategoricalCardinality = 60;
    private const long MaxGeographicCardinality = 500;

    public static IReadOnlyList<DimensionDefinition> Detect(DatasetProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        var dimensions = new List<DimensionDefinition>();

        foreach (var column in profile.Columns.Where(c => c.DataType is ColumnDataType.Date or ColumnDataType.DateTime))
        {
            dimensions.Add(new DimensionDefinition(
                $"dim:{SemanticModelBuilder.Slug(column.Name)}",
                column.Name,
                column.Name,
                DimensionKind.Temporal,
                column.DistinctCount,
                0.99,
                "Date columns support time-series grouping and range filters."));
        }

        foreach (var column in profile.Columns.Where(c => c.SemanticType == ColumnSemanticType.Geographic))
        {
            if (column.DistinctCount is < 2 or > MaxGeographicCardinality)
            {
                continue;
            }

            dimensions.Add(new DimensionDefinition(
                $"dim:{SemanticModelBuilder.Slug(column.Name)}",
                column.Name,
                column.Name,
                DimensionKind.Geographic,
                column.DistinctCount,
                0.85,
                $"'{column.Name}' names a geography, so it supports regional comparison."));
        }

        var categoricals = profile.Columns
            .Where(c => c.SemanticType == ColumnSemanticType.Categorical)
            .Where(c => c.DistinctCount is >= 2 and <= MaxCategoricalCardinality)
            .OrderByDescending(c => c.DataType == ColumnDataType.Text)
            .ThenBy(c => Math.Abs(c.DistinctCount - 10))
            .ThenBy(c => c.Index);

        foreach (var column in categoricals)
        {
            dimensions.Add(new DimensionDefinition(
                $"dim:{SemanticModelBuilder.Slug(column.Name)}",
                column.Name,
                column.Name,
                DimensionKind.Categorical,
                column.DistinctCount,
                0.8,
                $"'{column.Name}' has {column.DistinctCount} distinct values, which is readable in a chart."));
        }

        foreach (var column in profile.Columns.Where(c => c.DataType == ColumnDataType.Integer))
        {
            if (!SemanticHints.IsYearLike(column.Name) || column.DistinctCount is < 2 or > 40)
            {
                continue;
            }

            dimensions.Add(new DimensionDefinition(
                $"dim:{SemanticModelBuilder.Slug(column.Name)}",
                column.Name,
                column.Name,
                DimensionKind.Temporal,
                column.DistinctCount,
                0.7,
                $"'{column.Name}' looks like a year field and supports period grouping."));
        }

        return dimensions
            .GroupBy(d => d.Column, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .Take(MaxDimensions)
            .ToList();
    }
}
