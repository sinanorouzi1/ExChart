using ExChart.Analytics.Inference;
using ExChart.Analytics.Ingestion;
using ExChart.Domain.Data;
using Xunit;

namespace ExChart.Analytics.Tests;

public sealed class InferenceTests
{
    private static AnalyzedDataset AnalyzeCsv(string csv)
    {
        using var stream = Fixtures.Csv(csv);
        var sheets = WorkbookLoader.Load(stream, "data.csv");
        return TypeInference.Analyze(TableDetector.Detect(sheets[0]));
    }

    [Fact]
    public void CurrencyAndParenthesesAndGroupSeparatorsAreParsed()
    {
        var dataset = AnalyzeCsv("""
            Amount
            "$1,200.50"
            (500.25)
            300
            """);

        var column = dataset.Columns[0];
        Assert.Equal(ColumnDataType.Decimal, column.DataType);
        Assert.Equal(new object?[] { 1200.50m, -500.25m, 300m }, column.Values);
        Assert.True(column.Traits.HasCurrencySymbol);
        Assert.True(column.Traits.HasGroupSeparators);
    }

    [Fact]
    public void PercentagesBecomeFractionsAndAreAveraged()
    {
        var result = new AnalysisPipeline().Analyze(Fixtures.Csv("""
            Month,ConversionRate
            2024-01-01,12%
            2024-02-01,8%
            """), "rates.csv");

        var column = result.Profile.FindColumn("ConversionRate");
        Assert.Equal(ColumnSemanticType.Percentage, column!.SemanticType);
        Assert.Equal(0.12m, (decimal)column.Numeric!.Max!.Value);
        Assert.Equal(0.08m, (decimal)column.Numeric.Min!.Value);
        Assert.Contains(result.SemanticModel.Metrics, m =>
            m.Name == "ConversionRate" && m.Aggregation == Domain.Semantics.AggregationType.Average);
    }

    [Fact]
    public void AmbiguousNumberGroupingIsNotGuessed()
    {
        var dataset = AnalyzeCsv("""
            Value
            1,23
            4,56
            """);

        Assert.Equal(ColumnDataType.Text, dataset.Columns[0].DataType);
    }

    [Fact]
    public void LeadingZeroIdentifiersStayText()
    {
        var dataset = AnalyzeCsv("""
            Code
            007
            012
            """);

        Assert.Equal(ColumnDataType.Text, dataset.Columns[0].DataType);
        Assert.Equal("007", dataset.Columns[0].Values[0]);
    }

    [Fact]
    public void BooleanVocabularyIsRecognisedWithoutConvertingNumbers()
    {
        var booleans = AnalyzeCsv("IsActive\nyes\nno\ntrue\n");
        Assert.Equal(ColumnDataType.Boolean, booleans.Columns[0].DataType);

        var numbers = AnalyzeCsv("Flag\n1\n0\n1\n");
        Assert.Equal(ColumnDataType.Integer, numbers.Columns[0].DataType);
    }

    [Fact]
    public void MixedDateFormatsStayTextWithAnExplanation()
    {
        var result = new AnalysisPipeline().Analyze(Fixtures.Csv("""
            EventDate
            2024-01-01
            not a date
            """), "dates.csv");

        var column = result.Profile.FindColumn("EventDate");
        Assert.Equal(ColumnDataType.Text, column!.DataType);
        Assert.Contains(result.Profile.Issues, i => i.Code == "COLUMN_MIXED_FORMATS");
    }

    [Fact]
    public void TitleRowAboveHeaderIsSkipped()
    {
        var dataset = AnalyzeCsv("""
            Quarterly Sales Report,,,
            ,,,
            Region,Revenue,Units,Date
            North,100,2,2024-01-01
            South,200,3,2024-01-02
            """);

        Assert.Equal(["Region", "Revenue", "Units", "Date"], dataset.Columns.Select(c => c.Name));
        Assert.Equal(2, dataset.RowCount);
    }

    [Fact]
    public void WorksheetWithoutHeadersGetsSyntheticColumnNames()
    {
        var result = new AnalysisPipeline().Analyze(Fixtures.Csv("""
            1,2,3
            4,5,6
            7,8,9
            """), "grid.csv");

        Assert.Equal(["Column 1", "Column 2", "Column 3"], result.Profile.Columns.Select(c => c.Name));
        Assert.Equal(3, result.Profile.RowCount);
        Assert.Contains(result.Warnings, w => w.Contains("No clear header", StringComparison.Ordinal));
    }

    [Fact]
    public void DuplicateHeadersAreRenamedToStayUnique()
    {
        var dataset = AnalyzeCsv("""
            Value,Value,Value
            1,2,3
            """);

        Assert.Equal(["Value", "Value (2)", "Value (3)"], dataset.Columns.Select(c => c.Name));
    }

    [Fact]
    public void QuotedFieldsWithEmbeddedCommasAndQuotesAreParsed()
    {
        var dataset = AnalyzeCsv(""""
            Name,Note
            "Smith, John","He said ""hello"""
            """");

        Assert.Equal("Smith, John", dataset.Columns[0].Values[0]);
        Assert.Equal("He said \"hello\"", dataset.Columns[1].Values[0]);
    }

    [Fact]
    public void SemicolonDelimitedCsvIsDetected()
    {
        var dataset = AnalyzeCsv("Region;Revenue\nNorth;100\nSouth;200\n");

        Assert.Equal(["Region", "Revenue"], dataset.Columns.Select(c => c.Name));
        Assert.Equal(ColumnDataType.Integer, dataset.Columns[1].DataType);
    }
}
