using System.Globalization;
using ExChart.Analytics.Inference;
using ExChart.Analytics.Profiling;
using ExChart.Domain.Data;
using ExChart.Domain.Semantics;

namespace ExChart.Analytics.Semantics;

/// <summary>
/// Turns profiled columns into a validated semantic model. A metric is only emitted when the
/// underlying column type supports the aggregation, and every metric records why it exists.
/// </summary>
public static class SemanticModelBuilder
{
    private const int MaxMetrics = 8;

    public static SemanticModel Build(AnalyzedDataset dataset, DatasetProfile profile)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentNullException.ThrowIfNull(profile);

        var metrics = new List<MetricDefinition>();
        var usedIds = new HashSet<string>(StringComparer.Ordinal);

        var revenue = profile.Columns.FirstOrDefault(c =>
            IsNumericMeasure(c) && c.SemanticType == ColumnSemanticType.Currency && SemanticHints.IsRevenueLike(c.Name));
        var cost = profile.Columns.FirstOrDefault(c =>
            IsNumericMeasure(c) && c.SemanticType == ColumnSemanticType.Currency && SemanticHints.IsCostLike(c.Name));
        var profitColumn = profile.Columns.FirstOrDefault(c =>
            IsNumericMeasure(c) && c.SemanticType == ColumnSemanticType.Currency && c.Name.Contains("profit", StringComparison.OrdinalIgnoreCase));

        MetricDefinition? revenueMetric = null;
        MetricDefinition? costMetric = null;
        MetricDefinition? profitMetric = null;

        if (revenue is not null)
        {
            revenueMetric = AddSum(profile, revenue, metrics, usedIds, "currency");
        }

        if (cost is not null)
        {
            costMetric = AddSum(profile, cost, metrics, usedIds, "currency");
        }

        if (profitColumn is not null)
        {
            profitMetric = AddSum(profile, profitColumn, metrics, usedIds, "currency");
        }
        else if (revenueMetric is not null && costMetric is not null)
        {
            profitMetric = AddCalculated(
                "Profit",
                $"Revenue minus cost, calculated from '{revenue!.Name}' and '{cost!.Name}'.",
                new MetricExpression(MetricExpressionOperator.Subtract, revenueMetric.Id, costMetric.Id, null),
                "currency",
                metrics,
                usedIds);
        }

        if (revenueMetric is not null && profitMetric is not null && revenueMetric.Id != profitMetric.Id)
        {
            AddCalculated(
                "Profit Margin",
                "Profit divided by revenue. Returns an empty value when revenue is zero.",
                new MetricExpression(MetricExpressionOperator.Divide, profitMetric.Id, revenueMetric.Id, null),
                "percent",
                metrics,
                usedIds);
        }

        foreach (var column in profile.Columns)
        {
            if (metrics.Count >= MaxMetrics)
            {
                break;
            }

            if (!IsNumericMeasure(column) || metrics.Any(m => m.SourceColumn == column.Name))
            {
                continue;
            }

            switch (column.SemanticType)
            {
                case ColumnSemanticType.Currency when column.Name.Contains("price", StringComparison.OrdinalIgnoreCase):
                    AddAggregate(column, AggregationType.Average, "Average price across records.", "currency", metrics, usedIds);
                    break;
                case ColumnSemanticType.Currency:
                    AddSum(profile, column, metrics, usedIds, "currency");
                    break;
                case ColumnSemanticType.Percentage:
                    AddAggregate(column, AggregationType.Average, "Percentage values are averaged, never summed.", "percent", metrics, usedIds);
                    break;
                case ColumnSemanticType.Quantity:
                    AddAggregate(column, AggregationType.Sum, "Unit counts are additive across records.", "integer", metrics, usedIds);
                    break;
                case ColumnSemanticType.None when SemanticHints.SuggestsAverage(column.Name):
                    AddAggregate(column, AggregationType.Average, $"'{column.Name}' is an intensity or age-like value, so it is averaged.", "number", metrics, usedIds);
                    break;
                case ColumnSemanticType.None:
                    var allNonNegative = column.Numeric?.Min >= 0;
                    AddAggregate(
                        column,
                        AggregationType.Sum,
                        allNonNegative == true
                            ? $"'{column.Name}' is a numeric measure with non-negative values, so it is summed."
                            : $"'{column.Name}' contains negative values; it is summed because sums preserve signs.",
                        column.DataType == ColumnDataType.Integer ? "integer" : "number",
                        metrics,
                        usedIds);
                    break;
            }
        }

        var identifierColumns = profile.Columns
            .Where(c => c.SemanticType == ColumnSemanticType.Identifier && c.NonNullCount > 0)
            .OrderByDescending(c => SemanticHints.MentionsCustomer(c.Name))
            .ThenBy(c => c.Index)
            .Take(2);

        foreach (var column in identifierColumns)
        {
            if (metrics.Count >= MaxMetrics)
            {
                break;
            }

            var isCustomer = SemanticHints.MentionsCustomer(column.Name);
            var name = isCustomer ? "Customers" : $"{column.Name} (distinct)";
            var id = UniqueId(usedIds, $"metric:{Slug(name)}:distinct");
            metrics.Add(new MetricDefinition(
                id,
                name,
                $"Number of distinct values in '{column.Name}'.",
                AggregationType.DistinctCount,
                column.Name,
                "records",
                "integer",
                0.9,
                "An identifier-like column supports counting unique entities, not summing values."));
        }

        var dimensions = DimensionDetector.Detect(profile);
        return new SemanticModel(profile.SheetName, metrics, dimensions, DateTimeOffset.UtcNow);
    }

    private static bool IsNumericMeasure(ColumnProfile column) =>
        column.DataType is ColumnDataType.Integer or ColumnDataType.Decimal &&
        column.SemanticType is not ColumnSemanticType.Identifier;

    private static MetricDefinition? AddSum(
        DatasetProfile profile,
        ColumnProfile column,
        List<MetricDefinition> metrics,
        HashSet<string> usedIds,
        string format)
    {
        if (metrics.Count >= MaxMetrics)
        {
            return null;
        }

        var name = column.Name.Trim();
        var id = UniqueId(usedIds, $"metric:{Slug(name)}:sum");
        var metric = new MetricDefinition(
            id,
            name,
            $"Sum of '{column.Name}' across {profile.RowCount.ToString("N0", CultureInfo.InvariantCulture)} records.",
            AggregationType.Sum,
            column.Name,
            format == "currency" ? "currency" : null,
            format,
            0.95,
            $"'{column.Name}' is a currency-like numeric column, and totals are the standard business aggregation for it.");
        metrics.Add(metric);
        return metric;
    }

    private static void AddAggregate(
        ColumnProfile column,
        AggregationType aggregation,
        string rationale,
        string format,
        List<MetricDefinition> metrics,
        HashSet<string> usedIds)
    {
        if (metrics.Count >= MaxMetrics)
        {
            return;
        }

        var id = UniqueId(usedIds, $"metric:{Slug(column.Name)}:{aggregation.ToString().ToLowerInvariant()}");
        metrics.Add(new MetricDefinition(
            id,
            column.Name.Trim(),
            $"{aggregation} of '{column.Name}'.",
            aggregation,
            column.Name,
            format == "percent" ? "percent" : null,
            format,
            0.8,
            rationale));
    }

    private static MetricDefinition AddCalculated(
        string name,
        string description,
        MetricExpression expression,
        string format,
        List<MetricDefinition> metrics,
        HashSet<string> usedIds)
    {
        var id = UniqueId(usedIds, $"metric:{Slug(name)}:calculated");
        var metric = new MetricDefinition(
            id,
            name,
            description,
            AggregationType.None,
            null,
            format == "percent" ? "percent" : "currency",
            format,
            0.9,
            "Derived from validated metrics using a structured expression, never free-text SQL.",
            expression);
        metrics.Add(metric);
        return metric;
    }

    private static string UniqueId(HashSet<string> used, string candidate)
    {
        var id = candidate;
        var suffix = 2;
        while (!used.Add(id))
        {
            id = $"{candidate}-{suffix}";
            suffix++;
        }

        return id;
    }

    internal static string Slug(string text)
    {
        var chars = text.Trim().ToLowerInvariant()
            .Select(c => char.IsAsciiLetterOrDigit(c) ? c : '-')
            .ToArray();
        var slug = new string(chars).Trim('-');
        while (slug.Contains("--", StringComparison.Ordinal))
        {
            slug = slug.Replace("--", "-", StringComparison.Ordinal);
        }

        return slug.Length == 0 ? "value" : slug;
    }
}
