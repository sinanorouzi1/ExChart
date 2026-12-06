using ExChart.Analytics.Analytics;
using ExChart.Analytics.Inference;
using ExChart.Analytics.Ingestion;
using ExChart.Analytics.Profiling;
using ExChart.Analytics.Semantics;
using ExChart.Domain.Dashboards;
using ExChart.Domain.Data;
using ExChart.Domain.Semantics;

namespace ExChart.Analytics;

public sealed record AnalysisResult(
    string FileName,
    IReadOnlyList<string> SheetNames,
    string SelectedSheet,
    DatasetProfile Profile,
    SemanticModel SemanticModel,
    DashboardPlan Dashboard,
    IReadOnlyList<WidgetSeries> WidgetSeries,
    IReadOnlyList<string> Warnings,
    DateTimeOffset GeneratedAt);

/// <summary>
/// End-to-end analysis of one workbook: load, detect, infer, profile, model, plan.
/// Stages are pure and replaceable; persistence and job orchestration belong to the API/worker layer.
/// </summary>
public sealed class AnalysisPipeline
{
    /// <summary>Guard against unbounded memory use until the DuckDB/Parquet stage lands.</summary>
    public const int MaxRowsInMemory = 250_000;

    public AnalysisResult Analyze(Stream content, string fileName, string? sheetName = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var sheets = WorkbookLoader.Load(content, fileName);
        var warnings = new List<string>();

        var sheet = SelectSheet(sheets, sheetName);
        if (sheet.Rows.Count > MaxRowsInMemory)
        {
            throw new IngestionException(
                $"'{sheet.Name}' has {sheet.Rows.Count:N0} rows, above the {MaxRowsInMemory:N0}-row limit of the in-memory engine.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        var table = TableDetector.Detect(sheet);
        warnings.AddRange(table.Notes);

        var dataset = TypeInference.Analyze(table);
        cancellationToken.ThrowIfCancellationRequested();

        var profile = DatasetProfiler.Profile(dataset);
        var semanticModel = SemanticModelBuilder.Build(dataset, profile);
        var dashboard = DashboardPlanner.Plan(dataset, profile, semanticModel);
        var widgetSeries = WidgetSeriesBuilder.Build(dataset, profile, semanticModel, dashboard);

        if (dataset.RowCount == 0 && !warnings.Any(w => w.Contains("no data rows", StringComparison.Ordinal)))
        {
            warnings.Add("The selected worksheet has a header row but no data rows.");
        }

        return new AnalysisResult(
            fileName,
            sheets.Select(s => s.Name).ToList(),
            sheet.Name,
            profile,
            semanticModel,
            dashboard,
            widgetSeries,
            warnings,
            DateTimeOffset.UtcNow);
    }

    private static TabularSheet SelectSheet(IReadOnlyList<TabularSheet> sheets, string? requested)
    {
        if (!string.IsNullOrWhiteSpace(requested))
        {
            var match = sheets.FirstOrDefault(s =>
                string.Equals(s.Name, requested.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match is null)
            {
                throw new IngestionException(
                    $"Worksheet '{requested}' was not found. Available worksheets: {string.Join(", ", sheets.Select(s => s.Name))}.");
            }

            return match;
        }

        return sheets
            .OrderByDescending(s => s.Rows.Count)
            .ThenByDescending(s => s.Rows.Count == 0 ? 0 : s.Rows.Max(r => r.Length))
            .First();
    }
}
