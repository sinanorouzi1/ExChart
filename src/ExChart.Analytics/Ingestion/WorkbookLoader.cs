using System.Text;
using ExcelDataReader;

namespace ExChart.Analytics.Ingestion;

/// <summary>
/// Loads a workbook into raw rows. Format is decided by file signature first and extension second,
/// so a mislabelled file fails loudly instead of being parsed as the wrong format.
/// Macros are never executed: only cell values are read.
/// </summary>
public static class WorkbookLoader
{
    private static readonly string[] ExcelExtensions = [".xlsx", ".xlsm", ".xls"];

    static WorkbookLoader()
    {
        // ExcelDataReader defaults require Windows-1252 for legacy workbooks.
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }

    public static IReadOnlyList<TabularSheet> Load(Stream stream, string fileName)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        var header = ReadSignature(stream);

        if (extension == ".csv" || (!IsZip(header) && !IsOleCompound(header) && !ExcelExtensions.Contains(extension)))
        {
            var rows = CsvReader.Read(stream);
            if (rows.Count == 0)
            {
                throw new IngestionException("The CSV file contains no rows.");
            }

            return [new TabularSheet(SanitizeSheetName(Path.GetFileNameWithoutExtension(fileName)), rows)];
        }

        if (!IsZip(header) && !IsOleCompound(header))
        {
            throw new IngestionException(
                $"'{Path.GetFileName(fileName)}' is not a readable Excel workbook. Upload .xlsx, .xls or .csv.");
        }

        return ReadExcel(stream);
    }

    private static IReadOnlyList<TabularSheet> ReadExcel(Stream stream)
    {
        ExcelDataReader.ExcelReaderConfiguration config = new() { LeaveOpen = true, FallbackEncoding = Encoding.Latin1 };
        ExcelDataReader.IExcelDataReader? reader = null;
        try
        {
            reader = ExcelReaderFactory.CreateReader(stream, config);
            var sheets = new List<TabularSheet>();
            var sheetIndex = 0;

            do
            {
                sheetIndex++;
                var rows = new List<object?[]>();
                while (reader.Read())
                {
                    var row = new object?[reader.FieldCount];
                    for (var i = 0; i < reader.FieldCount; i++)
                    {
                        row[i] = reader.GetValue(i);
                    }

                    rows.Add(row);
                }

                var name = string.IsNullOrWhiteSpace(reader.Name) ? $"Sheet{sheetIndex}" : reader.Name;
                sheets.Add(new TabularSheet(name, rows));
            }
            while (reader.NextResult());

            if (sheets.Count == 0)
            {
                throw new IngestionException("The workbook does not contain any worksheets.");
            }

            return sheets;
        }
        catch (IngestionException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new IngestionException($"The workbook could not be read: {ex.Message}");
        }
        finally
        {
            reader?.Dispose();
        }
    }

    private static byte[] ReadSignature(Stream stream)
    {
        if (!stream.CanSeek)
        {
            throw new IngestionException("The upload stream must be seekable.");
        }

        var buffer = new byte[8];
        var read = stream.Read(buffer, 0, buffer.Length);
        stream.Position = 0;
        return buffer[..read];
    }

    // PK\x03\x04 - ZIP container used by XLSX/XLSM
    private static bool IsZip(byte[] header) =>
        header.Length >= 4 && header[0] == 0x50 && header[1] == 0x4B && header[2] == 0x03 && header[3] == 0x04;

    // D0 CF 11 E0 - OLE compound document used by legacy XLS
    private static bool IsOleCompound(byte[] header) =>
        header.Length >= 4 && header[0] == 0xD0 && header[1] == 0xCF && header[2] == 0x11 && header[3] == 0xE0;

    private static string SanitizeSheetName(string name) =>
        string.IsNullOrWhiteSpace(name) ? "Data" : name.Trim();
}
