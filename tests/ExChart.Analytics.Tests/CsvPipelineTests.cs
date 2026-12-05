using ExChart.Analytics.Analytics;
using ExChart.Analytics.Inference;
using ExChart.Analytics.Ingestion;
using ExChart.Domain.Data;
using ExChart.Domain.Dashboards;
using ExChart.Domain.Semantics;
using Xunit;

namespace ExChart.Analytics.Tests;

public sealed class CsvPipelineTests
{
    private readonly AnalysisPipeline _pipeline = new();

    private AnalysisResult AnalyzeSales() =>
        _pipeline.Analyze(Fixtures.Csv(Fixtures.SalesCsv), "sales.csv");

    [Fact]
    public void CsvPipelineInfersColumnsAndProfiles()
    {
        var result = AnalyzeSales();
        var profile = result.Profile;

        Assert.Equal("sales", result.SelectedSheet);
        Assert.Equal(6, profile.RowCount);
        Assert.Equal(7, profile.ColumnCount);

        var date = profile.FindColumn("Date");
        Assert.NotNull(date);
        Assert.Equal(ColumnDataType.Date, date.DataType);
        Assert.Equal(new DateTimeOffset(2024, 1, 5, 0, 0, 0, TimeSpan.Zero), date.Temporal!.Earliest);
        Assert.Equal(new DateTimeOffset(2024, 3, 25, 0, 0, 0, TimeSpan.Zero), date.Temporal.Latest);

        var sales = profile.FindColumn("SalesAmount");
        Assert.NotNull(sales);
        Assert.Equal(ColumnDataType.Integer, sales.DataType);
        Assert.Equal(ColumnSemanticType.Currency, sales.SemanticType);
        Assert.Equal(7000m, sales.Numeric!.Sum);
        Assert.Equal(1166.67, Math.Round(sales.Numeric.Mean!.Value, 2));

        var customers = profile.FindColumn("CustomerID");
        Assert.Equal(ColumnSemanticType.Identifier, customers!.SemanticType);
        Assert.Equal(4, customers.DistinctCount);
    }

    [Fact]
    public void SemanticModelDerivesValidatedProfitAndMargin()
    {
        var result = AnalyzeSales();
        var model = result.SemanticModel;

        var salesMetric = Assert.Single(model.Metrics, m => m.Name == "SalesAmount");
        Assert.Equal(AggregationType.Sum, salesMetric.Aggregation);
        Assert.Equal(7000m, AggregationEngine.Aggregate(
            TypeInference.Analyze(TableDetector.Detect(ToSheet(Fixtures.SalesCsv))),
            model,
            salesMetric));

        var profit = Assert.Single(model.Metrics, m => m.Name == "Profit");
        Assert.True(profit.IsCalculated);
        Assert.Equal(MetricExpressionOperator.Subtract, profit.Expression!.Operator);

        var margin = Assert.Single(model.Metrics, m => m.Name == "Profit Margin");
        Assert.Equal(MetricExpressionOperator.Divide, margin.Expression!.Operator);

        var dataset = TypeInference.Analyze(TableDetector.Detect(ToSheet(Fixtures.SalesCsv)));
        Assert.Equal(2950m, AggregationEngine.Aggregate(dataset, model, profit));
        Assert.Equal(
            Math.Round(2950m / 7000m, 6),
            Math.Round(AggregationEngine.Aggregate(dataset, model, margin)!.Value, 6));

        var customers = Assert.Single(model.Metrics, m => m.Aggregation == AggregationType.DistinctCount);
        Assert.Equal(4m, AggregationEngine.Aggregate(dataset, model, customers));
    }

    [Fact]
    public void DimensionsExcludeIdentifiersAndHighCardinalityColumns()
    {
        var result = AnalyzeSales();
        var dimensions = result.SemanticModel.Dimensions;

        Assert.Contains(dimensions, d => d.Column == "Date" && d.Kind == DimensionKind.Temporal);
        Assert.Contains(dimensions, d => d.Column == "Region" && d.Kind == DimensionKind.Geographic);
        Assert.DoesNotContain(dimensions, d => d.Column == "CustomerID");
    }

    [Fact]
    public void GroupingUsesCorrectMetricSemanticsPerGroup()
    {
        var result = AnalyzeSales();
        var dataset = TypeInference.Analyze(TableDetector.Detect(ToSheet(Fixtures.SalesCsv)));
        var region = Assert.Single(result.SemanticModel.Dimensions, d => d.Column == "Region");
        var salesMetric = Assert.Single(result.SemanticModel.Metrics, m => m.Name == "SalesAmount");

        var groups = AggregationEngine.GroupBy(dataset, result.Profile, result.SemanticModel, salesMetric, region);

        Assert.Equal(3, groups.Count);
        Assert.Equal("North", groups[0].Key);
        Assert.Equal(3600m, groups[0].Value);
        Assert.Equal("East", groups[1].Key);
        Assert.Equal(2000m, groups[1].Value);
        Assert.Equal(1400m, groups[2].Value);
    }

    [Fact]
    public void MonthlySeriesIsOrderedAndComplete()
    {
        var result = AnalyzeSales();
        var dataset = TypeInference.Analyze(TableDetector.Detect(ToSheet(Fixtures.SalesCsv)));
        var salesMetric = Assert.Single(result.SemanticModel.Metrics, m => m.Name == "SalesAmount");

        var periods = AggregationEngine.ByMonth(dataset, result.SemanticModel, salesMetric, "Date");

        Assert.Equal(new[] { "2024-01", "2024-02", "2024-03" }, periods.Select(p => p.Period));
        Assert.Equal(new[] { 1800m, 2300m, 2900m }, periods.Select(p => p.Value));
    }

    [Fact]
    public void DashboardPlanContainsSupportedSectionsOnly()
    {
        var result = AnalyzeSales();
        var plan = result.Dashboard;

        Assert.Contains(plan.Sections, s => s.Title == "Executive overview");
        Assert.Contains(plan.AllWidgets, w => w.Kind == WidgetKind.Kpi);
        Assert.Contains(plan.Sections, s => s.Id == "section-trend");
        Assert.Contains(plan.AllWidgets, w => w.Kind == WidgetKind.Line && w.DimensionId is not null);
        Assert.Contains(plan.Sections, s => s.Id == "section-breakdown");
        Assert.Contains(plan.Sections, s => s.Id == "section-composition");
        Assert.Contains(plan.Sections, s => s.Id == "section-detail");
        Assert.Contains(plan.Filters, f => f.Control == "date-range");
        Assert.Contains(plan.Filters, f => f.Control == "numeric-range");

        // Every section must carry at least one widget and every widget at least one metric.
        Assert.All(plan.Sections, s => Assert.NotEmpty(s.Widgets));
        Assert.All(plan.AllWidgets, w => Assert.NotEmpty(w.MetricIds));
        Assert.Contains(plan.OmittedSections, o => o.Contains("Anomaly detection", StringComparison.Ordinal));
    }

    [Fact]
    public void InsightsAreDerivedFromComputedValues()
    {
        var result = AnalyzeSales();
        var insights = result.Dashboard.Insights;

        var concentration = Assert.Single(insights, i => i.Title.Contains("Concentration", StringComparison.Ordinal));
        Assert.Contains("North", concentration.Detail);
        Assert.Contains("51%", concentration.Detail);

        var change = Assert.Single(insights, i => i.Title.Contains("Month-over-month", StringComparison.Ordinal));
        Assert.Contains("+26.1%", change.Detail);

        Assert.Contains(insights, i => i.Title == "Customer base" && i.Detail.Contains("4 distinct", StringComparison.Ordinal));
    }

    [Fact]
    public void CleanDatasetScoresFullQualityWithDisclosedMethodology()
    {
        var result = AnalyzeSales();

        Assert.Equal(100, result.Profile.Quality.Score);
        Assert.NotEmpty(result.Profile.Quality.Methodology);
        Assert.Equal(0, result.Profile.DuplicateRowCount);
        Assert.DoesNotContain(result.Profile.Issues, i => i.Severity == QualitySeverity.Error);
    }

    [Fact]
    public void EmptyWorkbookProducesEmptyColumnProfile()
    {
        var result = _pipeline.Analyze(Fixtures.Csv("Name,Value\n"), "empty.csv");

        Assert.Equal(0, result.Profile.RowCount);
        Assert.Equal(2, result.Profile.ColumnCount);
        Assert.Single(result.Warnings, w => w.Contains("no data rows", StringComparison.Ordinal));
    }

    [Fact]
    public void NotASpreadsheetIsRejectedWithActionableMessage()
    {
        var stream = new MemoryStream("this is not a workbook"u8.ToArray());

        var error = Assert.Throws<Ingestion.IngestionException>(() => _pipeline.Analyze(stream, "report.xlsx"));
        Assert.Contains("not a readable Excel workbook", error.Message);
    }

    [Fact]
    public void UnknownWorksheetNameIsRejectedAndListsAvailableSheets()
    {
        var error = Assert.Throws<Ingestion.IngestionException>(() =>
            _pipeline.Analyze(Fixtures.Csv(Fixtures.SalesCsv), "sales.csv", "Missing"));

        Assert.Contains("sales", error.Message);
    }

    private static Ingestion.TabularSheet ToSheet(string csv)
    {
        using var stream = Fixtures.Csv(csv);
        return Ingestion.WorkbookLoader.Load(stream, "data.csv")[0];
    }
}
