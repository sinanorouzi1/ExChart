namespace ExChart.Domain.Dashboards;

public enum WidgetKind
{
    Kpi = 0,
    Line,
    Area,
    Bar,
    HorizontalBar,
    StackedBar,
    GroupedBar,
    Pie,
    Donut,
    Scatter,
    Histogram,
    Heatmap,
    Treemap,
    Waterfall,
    BoxPlot,
    Table,
}

public enum InsightSeverity
{
    Information = 0,
    Positive,
    Warning,
}

public sealed record Insight(string Title, string Detail, InsightSeverity Severity);

/// <summary>
/// A widget is a declarative request for a visualization. It carries no rendering code and no
/// cached numbers: the frontend renders it and the analytics engine answers it.
/// </summary>
public sealed record DashboardWidget(
    string Id,
    string Title,
    WidgetKind Kind,
    IReadOnlyList<string> MetricIds,
    string? DimensionId,
    string Rationale);

public sealed record DashboardSection(
    string Id,
    string Title,
    string? Description,
    IReadOnlyList<DashboardWidget> Widgets);

public sealed record DashboardFilter(
    string Id,
    string Label,
    string? DimensionId,
    string Control,
    bool IsGlobal,
    string? MetricId = null);

public sealed record DashboardPlan(
    string Id,
    string Title,
    string Subtitle,
    string? PrimaryTemporalDimensionId,
    IReadOnlyList<DashboardFilter> Filters,
    IReadOnlyList<DashboardSection> Sections,
    IReadOnlyList<Insight> Insights,
    IReadOnlyList<string> OmittedSections,
    DateTimeOffset GeneratedAt)
{
    public IEnumerable<DashboardWidget> AllWidgets => Sections.SelectMany(s => s.Widgets);
}
