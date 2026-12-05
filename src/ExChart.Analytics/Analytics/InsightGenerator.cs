using System.Globalization;
using ExChart.Analytics.Inference;
using ExChart.Domain.Dashboards;
using ExChart.Domain.Data;
using ExChart.Domain.Semantics;

namespace ExChart.Analytics.Analytics;

/// <summary>
/// Produces findings only from computed values. Every insight is derived from an aggregation that
/// can be reproduced, and the numbers in the text come from those aggregations.
/// </summary>
internal static class InsightGenerator
{
    public static IReadOnlyList<Insight> Generate(
        AnalyzedDataset dataset,
        DatasetProfile profile,
        SemanticModel model,
        MetricDefinition? primaryMetric,
        DimensionDefinition? temporalDimension,
        DimensionDefinition? breakdownDimension)
    {
        var insights = new List<Insight>();
        if (primaryMetric is null)
        {
            return insights;
        }

        if (breakdownDimension is not null)
        {
            var groups = AggregationEngine.GroupBy(dataset, profile, model, primaryMetric, breakdownDimension, 25);
            var total = groups.Sum(g => g.Value);
            if (groups.Count >= 3 && total > 0)
            {
                var top = groups[0];
                var share = (double)(top.Value / total);
                if (share >= 0.35)
                {
                    insights.Add(new Insight(
                        $"Concentration in {breakdownDimension.Name}",
                        $"{top.Key} accounts for {Percent(share)} of {primaryMetric.Name.ToLowerInvariant()} ({Format(top.Value)} of {Format(total)} across {groups.Count} groups).",
                        InsightSeverity.Warning));
                }
            }
        }

        if (temporalDimension is not null)
        {
            var periods = AggregationEngine.ByMonth(dataset, model, primaryMetric, temporalDimension.Column);
            if (periods.Count >= 2)
            {
                var last = periods[^1];
                var previous = periods[^2];
                if (previous.Value != 0)
                {
                    var change = (last.Value - previous.Value) / Math.Abs(previous.Value);
                    insights.Add(new Insight(
                        $"Month-over-month change in {primaryMetric.Name}",
                        $"{primaryMetric.Name} moved from {Format(previous.Value)} in {previous.Period} to {Format(last.Value)} in {last.Period} ({(change * 100).ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture)}%).",
                        change >= 0 ? InsightSeverity.Positive : InsightSeverity.Warning));
                }

                var peak = periods.MaxBy(p => p.Value)!;
                insights.Add(new Insight(
                    "Strongest month",
                    $"{peak.Period} has the highest {primaryMetric.Name.ToLowerInvariant()} at {Format(peak.Value)}.",
                    InsightSeverity.Information));
            }

            var dateColumn = profile.FindColumn(temporalDimension.Column);
            if (dateColumn?.Temporal is { } temporal)
            {
                insights.Add(new Insight(
                    "Date coverage",
                    $"Data spans {temporal.Earliest:yyyy-MM-dd} to {temporal.Latest:yyyy-MM-dd} ({temporal.DistinctDays.ToString("N0", CultureInfo.InvariantCulture)} distinct days).",
                    InsightSeverity.Information));
            }
        }

        var customerMetric = model.Metrics.FirstOrDefault(m =>
            m.Aggregation == AggregationType.DistinctCount &&
            m.Name.Contains("customer", StringComparison.OrdinalIgnoreCase));
        if (customerMetric is not null)
        {
            var value = AggregationEngine.Aggregate(dataset, model, customerMetric);
            if (value is not null)
            {
                insights.Add(new Insight(
                    "Customer base",
                    $"{customerMetric.Name}: {value.Value.ToString("N0", CultureInfo.InvariantCulture)} distinct entities were found.",
                    InsightSeverity.Information));
            }
        }

        var blockingIssues = profile.Issues.Count(i => i.Severity >= QualitySeverity.Warning);
        if (blockingIssues > 0)
        {
            insights.Add(new Insight(
                "Data quality needs review",
                $"Data quality scored {profile.Quality.Score}/100 with {blockingIssues} warning(s) or error(s). Open the data quality report before relying on these figures.",
                InsightSeverity.Warning));
        }

        return insights.Take(5).ToList();
    }

    private static string Format(decimal value) => value.ToString("#,##0.##", CultureInfo.InvariantCulture);

    private static string Percent(double fraction) =>
        (fraction * 100).ToString("0", CultureInfo.InvariantCulture) + "%";
}
