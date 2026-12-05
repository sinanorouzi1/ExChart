using ExChart.Domain.Data;
using ExChart.Domain.Semantics;
using Xunit;

namespace ExChart.Analytics.Tests;

public sealed class QualityAndPlanningTests
{
    private readonly AnalysisPipeline _pipeline = new();

    [Fact]
    public void DuplicatesAndMissingValuesReduceQualityScore()
    {
        var result = _pipeline.Analyze(Fixtures.Csv("""
            Name,Value
            A,10
            A,10
            B,
            """), "quality.csv");

        Assert.Equal(1, result.Profile.DuplicateRowCount);
        Assert.InRange(result.Profile.Quality.Score, 80, 90);
        Assert.Contains(result.Profile.Issues, i => i.Code == "DUPLICATE_ROWS");
        Assert.Contains(result.Profile.Issues, i => i.Code == "COLUMN_MISSING");
        Assert.Contains(result.Dashboard.Insights, i => i.Title == "Data quality needs review");
    }

    [Fact]
    public void RepeatingEntityKeysAreInformationalNotWarnings()
    {
        var result = _pipeline.Analyze(Fixtures.Csv("""
            CustomerID,Amount
            C-1,10
            C-1,20
            C-2,30
            """), "repeat.csv");

        Assert.Contains(result.Profile.Issues, i =>
            i.Code == "IDENTIFIER_REPEATS" && i.Severity == QualitySeverity.Info);
        Assert.DoesNotContain(result.Profile.Issues, i => i.Code == "IDENTIFIER_NOT_UNIQUE");
    }

    [Fact]
    public void DatasetWithoutDatesOmitsTimeSeriesSectionWithReason()
    {
        var result = _pipeline.Analyze(Fixtures.Csv("""
            Product,Amount
            Alpha,10
            Beta,20
            Gamma,30
            """), "simple.csv");

        Assert.DoesNotContain(result.Dashboard.Sections, s => s.Id == "section-trend");
        Assert.Contains(result.Dashboard.OmittedSections, o => o.StartsWith("Time-series", StringComparison.Ordinal));
        Assert.Contains(result.Dashboard.AllWidgets, w => w.Kind == Domain.Dashboards.WidgetKind.Kpi);
    }

    [Fact]
    public void DatasetWithoutMeasuresOmitsKpiAndFinancialSections()
    {
        var result = _pipeline.Analyze(Fixtures.Csv("""
            Name,City
            Alpha,Berlin
            Beta,Paris
            Gamma,Rome
            """), "text.csv");

        Assert.Empty(result.SemanticModel.Metrics);
        Assert.DoesNotContain(result.Dashboard.Sections, s => s.Title == "Executive overview");
        Assert.Contains(result.Dashboard.OmittedSections, o => o.Contains("Financial and additive", StringComparison.Ordinal));
        Assert.Contains(result.Profile.Issues, i => i.Code == "NO_MEASURES");
    }

    [Fact]
    public void NumericIdentifiersAreCountedNotSummed()
    {
        var result = _pipeline.Analyze(Fixtures.Csv("""
            OrderID,Amount
            1001,10
            1002,20
            1003,30
            """), "orders.csv");

        var orderColumn = result.Profile.FindColumn("OrderID");
        Assert.Equal(ColumnSemanticType.Identifier, orderColumn!.SemanticType);
        Assert.DoesNotContain(result.SemanticModel.Metrics, m => m.SourceColumn == "OrderID" && m.Aggregation == AggregationType.Sum);
        Assert.Contains(result.SemanticModel.Metrics, m => m.SourceColumn == "OrderID" && m.Aggregation == AggregationType.DistinctCount);
    }

    [Fact]
    public void NegativeValuesStillSupportSumMetrics()
    {
        var result = _pipeline.Analyze(Fixtures.Csv("""
            Region,Adjustment
            North,-10
            South,25
            """), "adjustments.csv");

        var metric = Assert.Single(result.SemanticModel.Metrics, m => m.SourceColumn == "Adjustment");
        Assert.Equal(AggregationType.Sum, metric.Aggregation);
    }

    [Fact]
    public void NumericMeasureWithoutRowsIsNotReportedAsKpiValue()
    {
        var result = _pipeline.Analyze(Fixtures.Csv("""
            Revenue,Region
            ,North
            ,South
            """), "blank-measure.csv");

        var revenue = result.Profile.FindColumn("Revenue");
        Assert.Equal(ColumnDataType.Text, revenue!.DataType);
        Assert.Empty(result.Dashboard.Sections);
    }
}
