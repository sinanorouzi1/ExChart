using System.Globalization;
using ExChart.Analytics.Ingestion;
using ExChart.Analytics.Inference;
using ExChart.Analytics.Statistics;
using ExChart.Domain.Data;
using ExChart.Domain.Semantics;

namespace ExChart.Analytics.Analytics;

public sealed record CategoryValue(string Key, decimal Value, long RecordCount);
public sealed record PeriodValue(string Period, DateTimeOffset Start, decimal Value, long RecordCount);

/// <summary>
/// Executes validated metric definitions over in-memory data. This is the single place where
/// aggregation semantics live; the dashboard planner, insights and assistant all reuse it rather
/// than re-deriving numbers.
/// </summary>
public static class AggregationEngine
{
    public static decimal? Aggregate(AnalyzedDataset dataset, SemanticModel model, MetricDefinition metric) =>
        Compute(dataset, model, metric, Enumerable.Range(0, dataset.RowCount));

    public static IReadOnlyList<CategoryValue> GroupBy(
        AnalyzedDataset dataset,
        DatasetProfile profile,
        SemanticModel model,
        MetricDefinition metric,
        DimensionDefinition dimension,
        int maxGroups = 10)
    {
        var columnIndex = FindColumnIndex(dataset, dimension.Column);
        if (columnIndex < 0)
        {
            return [];
        }

        var groups = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        for (var row = 0; row < dataset.RowCount; row++)
        {
            var value = dataset.Columns[columnIndex].Values[row];
            if (value is null)
            {
                continue;
            }

            var key = FormatDimensionValue(value, dimension.Kind);
            if (!groups.TryGetValue(key, out var rows))
            {
                rows = [];
                groups[key] = rows;
            }

            rows.Add(row);
        }

        var results = new List<CategoryValue>(groups.Count);
        foreach (var (key, rows) in groups)
        {
            var value = Compute(dataset, model, metric, rows);
            if (value is not null)
            {
                results.Add(new CategoryValue(key, value.Value, rows.Count));
            }
        }

        return results
            .OrderByDescending(r => r.Value)
            .ThenBy(r => r.Key, StringComparer.Ordinal)
            .Take(maxGroups)
            .ToList();
    }

    public static IReadOnlyList<PeriodValue> ByMonth(
        AnalyzedDataset dataset,
        SemanticModel model,
        MetricDefinition metric,
        string dateColumn,
        int maxPeriods = 24)
    {
        var columnIndex = FindColumnIndex(dataset, dateColumn);
        if (columnIndex < 0)
        {
            return [];
        }

        var groups = new Dictionary<(int Year, int Month), List<int>>();
        for (var row = 0; row < dataset.RowCount; row++)
        {
            if (dataset.Columns[columnIndex].Values[row] is not DateTimeOffset date)
            {
                continue;
            }

            var key = (date.Year, date.Month);
            if (!groups.TryGetValue(key, out var rows))
            {
                rows = [];
                groups[key] = rows;
            }

            rows.Add(row);
        }

        var results = new List<PeriodValue>(groups.Count);
        foreach (var ((year, month), rows) in groups)
        {
            var value = Compute(dataset, model, metric, rows);
            if (value is null)
            {
                continue;
            }

            var start = new DateTimeOffset(year, month, 1, 0, 0, 0, TimeSpan.Zero);
            results.Add(new PeriodValue(start.ToString("yyyy-MM", CultureInfo.InvariantCulture), start, value.Value, rows.Count));
        }

        return results
            .OrderBy(r => r.Start)
            .TakeLast(maxPeriods)
            .ToList();
    }

    public static decimal? Compute(
        AnalyzedDataset dataset,
        SemanticModel model,
        MetricDefinition metric,
        IEnumerable<int> rows)
    {
        var rowList = rows as IReadOnlyList<int> ?? rows.ToList();

        if (metric.Expression is { } expression)
        {
            return Evaluate(dataset, model, expression, rowList);
        }

        if (metric.Aggregation == AggregationType.Count)
        {
            return rowList.Count;
        }

        if (metric.SourceColumn is null)
        {
            return null;
        }

        var columnIndex = FindColumnIndex(dataset, metric.SourceColumn);
        if (columnIndex < 0)
        {
            return null;
        }

        var column = dataset.Columns[columnIndex];
        if (metric.Aggregation == AggregationType.DistinctCount)
        {
            var distinct = new HashSet<string>(StringComparer.Ordinal);
            foreach (var row in rowList)
            {
                var value = column.Values[row];
                if (value is not null)
                {
                    distinct.Add(Profiling.DatasetProfiler.CanonicalKey(value));
                }
            }

            return distinct.Count;
        }

        var values = new List<decimal>(rowList.Count);
        foreach (var row in rowList)
        {
            if (column.Values[row] is decimal number)
            {
                values.Add(number);
            }
        }

        if (values.Count == 0)
        {
            return null;
        }

        return metric.Aggregation switch
        {
            AggregationType.Sum => values.Sum(),
            AggregationType.Average => (decimal)values.Average(d => (double)d),
            AggregationType.Median => (decimal?)Descriptive.Median(values.Select(d => (double)d).Order().ToList()),
            AggregationType.Min => values.Min(),
            AggregationType.Max => values.Max(),
            _ => null,
        };
    }

    private static decimal? Evaluate(
        AnalyzedDataset dataset,
        SemanticModel model,
        MetricExpression expression,
        IReadOnlyList<int> rows)
    {
        var leftMetric = model.Metrics.FirstOrDefault(m => m.Id == expression.LeftMetricId);
        var rightMetric = expression.RightMetricId is null
            ? null
            : model.Metrics.FirstOrDefault(m => m.Id == expression.RightMetricId);

        if (leftMetric is null || (expression.RightMetricId is not null && rightMetric is null))
        {
            return null;
        }

        var left = Compute(dataset, model, leftMetric, rows);
        if (left is null)
        {
            return null;
        }

        var right = rightMetric is null ? expression.Constant : Compute(dataset, model, rightMetric, rows);
        if (expression.Operator != MetricExpressionOperator.Divide && right is null && expression.Constant is null)
        {
            return null;
        }

        var divisor = right ?? expression.Constant;
        return expression.Operator switch
        {
            MetricExpressionOperator.Add => divisor is null ? null : left + divisor,
            MetricExpressionOperator.Subtract => divisor is null ? null : left - divisor,
            MetricExpressionOperator.Multiply => divisor is null ? null : left * divisor,
            MetricExpressionOperator.Divide => divisor is null or 0 ? null : left / divisor,
            _ => null,
        };
    }

    public static int FindColumnIndex(AnalyzedDataset dataset, string columnName)
    {
        for (var i = 0; i < dataset.Columns.Count; i++)
        {
            if (string.Equals(dataset.Columns[i].Name, columnName, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return -1;
    }

    private static string FormatDimensionValue(object value, DimensionKind kind) => kind switch
    {
        DimensionKind.Temporal when value is DateTimeOffset date => date.ToString("yyyy-MM", CultureInfo.InvariantCulture),
        DimensionKind.Temporal when value is decimal year => ValueCoercion.FormatNumber(year),
        _ => ValueCoercion.AsText(value),
    };
}
