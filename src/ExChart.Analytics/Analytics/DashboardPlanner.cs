using System.Globalization;
using ExChart.Analytics.Inference;
using ExChart.Analytics.Semantics;
using ExChart.Domain.Dashboards;
using ExChart.Domain.Data;
using ExChart.Domain.Semantics;

namespace ExChart.Analytics.Analytics;

/// <summary>
/// Builds a dashboard plan from what the data can actually support. Sections are emitted only when
/// their preconditions hold, and every omission is recorded with the reason.
/// </summary>
public static class DashboardPlanner
{
    public static DashboardPlan Plan(AnalyzedDataset dataset, DatasetProfile profile, SemanticModel model)
    {
        ArgumentNullException.ThrowIfNull(dataset);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(model);

        var omitted = new List<string>();
        var sections = new List<DashboardSection>();

        var temporalDimension = model.Dimensions.FirstOrDefault(d =>
            d.Kind == DimensionKind.Temporal &&
            profile.FindColumn(d.Column)?.DataType is ColumnDataType.Date or ColumnDataType.DateTime);
        var breakdownDimension = model.Dimensions
            .Where(d => d.Kind is DimensionKind.Categorical or DimensionKind.Geographic)
            .OrderByDescending(d => d.Cardinality is >= 3 and <= 15)
            .ThenBy(d => d.Cardinality)
            .FirstOrDefault();

        // Prefer a revenue-like additive measure, then profit, then any additive metric.
        var revenueColumn = profile.Columns.FirstOrDefault(c =>
            c.IsMeasure && c.SemanticType == ColumnSemanticType.Currency && Profiling.SemanticHints.IsRevenueLike(c.Name));

        var primaryMetric = model.Metrics.FirstOrDefault(m =>
                revenueColumn is not null && m.SourceColumn == revenueColumn.Name && m.Aggregation == AggregationType.Sum)
            ?? model.Metrics.FirstOrDefault(m => m.Name.Contains("profit", StringComparison.OrdinalIgnoreCase))
            ?? model.Metrics.FirstOrDefault(m => m.Aggregation is AggregationType.Sum or AggregationType.DistinctCount)
            ?? model.Metrics.FirstOrDefault();

        // Executive overview: KPI cards only for metrics whose aggregate exists.
        var kpiWidgets = new List<DashboardWidget>();
        foreach (var metric in model.Metrics.Take(6))
        {
            var value = AggregationEngine.Aggregate(dataset, model, metric);
            if (value is null)
            {
                continue;
            }

            kpiWidgets.Add(new DashboardWidget(
                $"kpi-{SemanticModelBuilder.Slug(metric.Name)}",
                metric.Name,
                WidgetKind.Kpi,
                [metric.Id],
                null,
                $"Headline value for {metric.Name}: {metric.Description}"));
        }

        if (kpiWidgets.Count > 0)
        {
            sections.Add(new DashboardSection(
                "section-overview",
                "Executive overview",
                "Headline metrics that summarise the whole dataset.",
                kpiWidgets));
        }
        else
        {
            omitted.Add("Executive overview KPI cards were omitted because no metric produced a value.");
        }

        if (temporalDimension is not null && primaryMetric is not null)
        {
            var periods = AggregationEngine.ByMonth(dataset, model, primaryMetric, temporalDimension.Column);
            if (periods.Count >= 2)
            {
                sections.Add(new DashboardSection(
                    "section-trend",
                    "Trend over time",
                    $"Monthly {primaryMetric.Name.ToLowerInvariant()} across {periods.Count} periods.",
                    [
                        new DashboardWidget(
                            "trend-primary",
                            $"{primaryMetric.Name} by month",
                            WidgetKind.Line,
                            [primaryMetric.Id],
                            temporalDimension.Id,
                            "A continuous monthly series is the correct form for a time trend."),
                    ]));
            }
            else
            {
                omitted.Add("The time-series section was omitted because the date column does not span at least two months.");
            }
        }
        else if (temporalDimension is null)
        {
            omitted.Add("Time-series analysis was omitted because no usable date column was found.");
        }

        if (breakdownDimension is not null && primaryMetric is not null)
        {
            var groups = AggregationEngine.GroupBy(dataset, profile, model, primaryMetric, breakdownDimension, 10);
            if (groups.Count >= 2)
            {
                var readable = groups.Count <= 8 ? WidgetKind.Bar : WidgetKind.HorizontalBar;
                sections.Add(new DashboardSection(
                    "section-breakdown",
                    $"Performance by {breakdownDimension.Name.ToLowerInvariant()}",
                    $"Top {groups.Count} values of {breakdownDimension.Name} ranked by {primaryMetric.Name}.",
                    [
                        new DashboardWidget(
                            "breakdown-primary",
                            $"{primaryMetric.Name} by {breakdownDimension.Name}",
                            readable,
                            [primaryMetric.Id],
                            breakdownDimension.Id,
                            groups.Count <= 8
                                ? "Few enough categories to label on a vertical bar chart."
                                : "Many categories are more readable as a sorted horizontal bar chart."),
                    ]));

                if (groups.Count is >= 3 and <= 8 && groups.All(g => g.Value >= 0))
                {
                    sections.Add(new DashboardSection(
                        "section-composition",
                        "Composition",
                        $"How {breakdownDimension.Name} contributes to total {primaryMetric.Name}.",
                        [
                            new DashboardWidget(
                                "composition-share",
                                $"{primaryMetric.Name} share by {breakdownDimension.Name}",
                                WidgetKind.Donut,
                                [primaryMetric.Id],
                                breakdownDimension.Id,
                                "Part-to-whole comparison with few categories and non-negative values only."),
                        ]));
                }
                else
                {
                    omitted.Add("The composition section was omitted because the breakdown has too many categories or contains negative values.");
                }
            }
        }
        else if (breakdownDimension is null)
        {
            omitted.Add("Breakdown and composition sections were omitted because no low-cardinality grouping column was found.");
        }

        if (!model.Metrics.Any(m => m.Aggregation == AggregationType.Sum))
        {
            omitted.Add("Financial and additive performance sections were omitted because no additive measure column was found.");
        }

        var measureColumns = profile.Columns.Where(c => c.IsMeasure).ToList();
        if (measureColumns.Count > 0)
        {
            var histogramColumn = measureColumns
                .OrderByDescending(c => c.Numeric?.Count ?? 0)
                .First();
            var metricForColumn = model.Metrics.FirstOrDefault(m => m.SourceColumn == histogramColumn.Name);
            if (metricForColumn is not null && (histogramColumn.Numeric?.Count ?? 0) >= 20)
            {
                sections.Add(new DashboardSection(
                    "section-distribution",
                    "Distribution",
                    $"How values of {histogramColumn.Name} are spread.",
                    [
                        new DashboardWidget(
                            "distribution-histogram",
                            $"Distribution of {histogramColumn.Name}",
                            WidgetKind.Histogram,
                            [metricForColumn.Id],
                            null,
                            "A histogram answers spread and skew questions that an average hides."),
                    ]));
            }
        }

        if (breakdownDimension is not null && model.Metrics.Count > 1)
        {
            sections.Add(new DashboardSection(
                "section-detail",
                "Detail table",
                "Underlying category totals for verification.",
                [
                    new DashboardWidget(
                        "detail-table",
                        $"Totals by {breakdownDimension.Name}",
                        WidgetKind.Table,
                        model.Metrics.Take(4).Select(m => m.Id).ToList(),
                        breakdownDimension.Id,
                        "A table exposes the exact numbers behind the charts."),
                ]));
        }

        var filters = new List<DashboardFilter>();
        if (temporalDimension is not null)
        {
            filters.Add(new DashboardFilter(
                "filter-date",
                $"Date range ({temporalDimension.Name})",
                temporalDimension.Id,
                "date-range",
                true));
        }

        if (breakdownDimension is not null && breakdownDimension.Cardinality <= 50)
        {
            filters.Add(new DashboardFilter(
                "filter-" + SemanticModelBuilder.Slug(breakdownDimension.Name),
                breakdownDimension.Name,
                breakdownDimension.Id,
                "multi-select",
                true));
        }

        if (primaryMetric?.SourceColumn is not null && profile.FindColumn(primaryMetric.SourceColumn) is { Numeric: not null })
        {
            filters.Add(new DashboardFilter(
                "filter-" + SemanticModelBuilder.Slug(primaryMetric.SourceColumn),
                primaryMetric.Name,
                null,
                "numeric-range",
                true,
                primaryMetric.Id));
        }

        omitted.Add("Anomaly detection and forecasting are not included in this build.");

        var insights = InsightGenerator.Generate(dataset, profile, model, primaryMetric, temporalDimension, breakdownDimension);

        return new DashboardPlan(
            $"dashboard:{SemanticModelBuilder.Slug(profile.SheetName)}",
            profile.SheetName,
            $"Generated from {profile.RowCount.ToString("N0", CultureInfo.InvariantCulture)} rows and {profile.ColumnCount} columns on {DateTimeOffset.UtcNow:yyyy-MM-dd}.",
            temporalDimension?.Id,
            filters,
            sections,
            insights,
            omitted,
            DateTimeOffset.UtcNow);
    }
}
