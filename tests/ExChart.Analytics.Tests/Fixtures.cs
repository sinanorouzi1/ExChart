using System.Text;
using ClosedXML.Excel;

namespace ExChart.Analytics.Tests;

internal static class Fixtures
{
    public const string SalesCsv = """
        Date,Region,Product,Units,SalesAmount,CostAmount,CustomerID
        2024-01-05,North,Alpha,2,"$1,200.00","$700.00",C-001
        2024-01-18,South,Alpha,1,$600.00,$400.00,C-002
        2024-02-02,North,Beta,3,"$1,500.00","$900.00",C-001
        2024-02-20,South,Beta,2,"$800.00","$500.00",C-003
        2024-03-11,North,Alpha,1,"$900.00","$450.00",C-002
        2024-03-25,East,Gamma,4,"$2,000.00","$1,100.00",C-004
        """;

    public static Stream Csv(string text) => new MemoryStream(Encoding.UTF8.GetBytes(text));

    public static Stream Xlsx(Action<XLWorkbook> configure)
    {
        using var workbook = new XLWorkbook();
        configure(workbook);
        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return stream;
    }
}
