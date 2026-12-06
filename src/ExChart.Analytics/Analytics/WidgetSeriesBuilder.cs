using ExChart.Analytics.Inference;
using ExChart.Domain.Dashboards;
using ExChart.Domain.Data;
using ExChart.Domain.Semantics;

namespace ExChart.Analytics.Analytics;

/// <summary>One computed value behind a widget: a KPI, a category bar or a monthly point.</summary>
public sealed record WidgetDataPoint(
    string MetricKey,
    string? DimensionValue,
    DateTimeOffset? PeriodStart,
    decimal Value,
    long RecordCount);

public sealed record WidgetSeries(string WidgetId, IReadOnlyList<WidgetDataPoint> Points);

/// <summary>
/// Executes every widget in a generated dashboard plan against the analysed rows. The values are
/// computed once, from the same data the profile describes, and stored with the immutable dataset
/// version so a dashboard can never render numbers that no longer match its source.
/// </summary>
public static class WidgetSeriesBuilder
{
    public static IReadOnlyList<WidgetSeries> Build(
        AnalyzedDataset dataset,
        DatasetProfile profile,
        SemanticModel model,
        DashboardPlan plan)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(plan);

        var series = new List<WidgetSeries>(plan.AllWidgets.Count());
        foreach (var widget in plan.AllWidgets)
        {
            var dimension = widget.DimensionId is null
                ? null
                : model.Dimensions.FirstOrDefault(d => d.Id == widget.DimensionId);

            var points = new List<WidgetDataPoint>();
            foreach (var metricId in widget.MetricIds)
            {
                var metric = model.Metrics.FirstOrDefault(m => m.Id == metricId);
                if (metric is null)
                {
                    continue;
                }

                if (dimension is null)
                {
                    var value = AggregationEngine.Aggregate(dataset, model, metric);
                    if (value is not null)
                    {
                        points.Add(new WidgetDataPoint(metric.Id, null, null, value.Value, dataset.RowCount));
                    }
                }
                else if (dimension.Kind == DimensionKind.Temporal)
                {
                    foreach (var period in AggregationEngine.ByMonth(dataset, model, metric, dimension.Column))
                    {
                        points.Add(new WidgetDataPoint(
                            metric.Id, period.Period, period.Start, period.Value, period.RecordCount));
                    }
                }
                else
                {
                    foreach (var group in AggregationEngine.GroupBy(dataset, profile, model, metric, dimension))
                    {
                        points.Add(new WidgetDataPoint(
                            metric.Id, group.Key, null, group.Value, group.RecordCount));
                    }
                }
            }

            series.Add(new WidgetSeries(widget.Id, points));
        }

        return series;
    }
}
