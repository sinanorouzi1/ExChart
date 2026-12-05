using ClosedXML.Excel;
using ExChart.Domain.Data;
using Xunit;

namespace ExChart.Analytics.Tests;

public sealed class ExcelIngestionTests
{
    private readonly AnalysisPipeline _pipeline = new();

    private static Stream SalesWorkbook() => Fixtures.Xlsx(workbook =>
    {
        var summary = workbook.AddWorksheet("Summary");
        summary.Cell("A1").Value = "Quarterly report";

        var data = workbook.AddWorksheet("Data");
        data.Cell("A1").Value = "Date";
        data.Cell("B1").Value = "Region";
        data.Cell("C1").Value = "Revenue";
        data.Cell("A2").Value = new DateTime(2024, 1, 1);
        data.Cell("B2").Value = "North";
        data.Cell("C2").Value = 100.5;
        data.Cell("A3").Value = new DateTime(2024, 1, 2);
        data.Cell("B3").Value = "South";
        data.Cell("C3").Value = 200;
        data.Cell("A4").Value = new DateTime(2024, 2, 1);
        data.Cell("B4").Value = "North";
        data.Cell("C4").Value = 50.25;
    });

    [Fact]
    public void WorkbookSheetWithMostRowsIsSelectedAndTypedValuesSurvive()
    {
        var result = _pipeline.Analyze(SalesWorkbook(), "book.xlsx");

        Assert.Equal("Data", result.SelectedSheet);
        Assert.Equal(new[] { "Summary", "Data" }, result.SheetNames);
        Assert.Equal(3, result.Profile.RowCount);

        var revenue = result.Profile.FindColumn("Revenue");
        Assert.Equal(ColumnDataType.Decimal, revenue!.DataType);
        Assert.Equal(350.75m, revenue.Numeric!.Sum);

        var date = result.Profile.FindColumn("Date");
        Assert.Equal(ColumnDataType.Date, date!.DataType);
    }

    [Fact]
    public void RequestedWorksheetIsUsed()
    {
        var result = _pipeline.Analyze(SalesWorkbook(), "book.xlsx", "Summary");

        Assert.Equal("Summary", result.SelectedSheet);
        Assert.Equal(1, result.Profile.RowCount);
    }

    [Fact]
    public void DuplicateRowInWorkbookIsDetected()
    {
        var stream = Fixtures.Xlsx(workbook =>
        {
            var sheet = workbook.AddWorksheet("Data");
            sheet.Cell("A1").Value = "Region";
            sheet.Cell("B1").Value = "Revenue";
            sheet.Cell("A2").Value = "North";
            sheet.Cell("B2").Value = 10;
            sheet.Cell("A3").Value = "North";
            sheet.Cell("B3").Value = 10;
        });

        var result = _pipeline.Analyze(stream, "duplicates.xlsx");

        Assert.Equal(1, result.Profile.DuplicateRowCount);
        Assert.Contains(result.Profile.Issues, i => i.Code == "DUPLICATE_ROWS");
    }
}
