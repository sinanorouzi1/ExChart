using ExChart.Analytics.Ingestion;
using ExChart.Domain.Data;

namespace ExChart.Analytics.Inference;

public sealed record InferredColumn(
    string Name,
    ColumnDataType DataType,
    double Confidence,
    IReadOnlyList<object?> Values,
    NumberTraits Traits,
    IReadOnlyList<string> Rationale);

public sealed record AnalyzedDataset(string Name, int RowCount, IReadOnlyList<InferredColumn> Columns);

/// <summary>
/// Infers a physical type per column and produces normalized values used by every later stage.
/// Confidence is defined as the share of non-blank cells that conform to the chosen type, so the
/// number always has a literal meaning.
/// </summary>
public static class TypeInference
{
    public static AnalyzedDataset Analyze(DetectedTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        var columns = new List<InferredColumn>(table.Headers.Count);
        for (var c = 0; c < table.Headers.Count; c++)
        {
            var raw = new object?[table.Rows.Count];
            for (var r = 0; r < table.Rows.Count; r++)
            {
                raw[r] = c < table.Rows[r].Length ? table.Rows[r][c] : null;
            }

            columns.Add(Infer(table.Headers[c], raw));
        }

        return new AnalyzedDataset(table.SheetName, table.Rows.Count, columns);
    }

    private static InferredColumn Infer(string name, object?[] raw)
    {
        var rationale = new List<string>();
        var nonBlank = new List<int>();
        for (var i = 0; i < raw.Length; i++)
        {
            if (!ValueCoercion.IsBlank(raw[i]))
            {
                nonBlank.Add(i);
            }
        }

        if (nonBlank.Count == 0)
        {
            rationale.Add("The column is empty.");
            return new InferredColumn(name, ColumnDataType.Text, 1.0, new object?[raw.Length], NumberTraits.None, rationale);
        }

        var hasLeadingZeroText = nonBlank.All(i =>
            raw[i] is string s && s.Length > 1 && s[0] == '0' && s.All(char.IsAsciiDigit));

        if (!hasLeadingZeroText && TryBoolean(raw, nonBlank, rationale, out var booleans))
        {
            return new InferredColumn(name, ColumnDataType.Boolean, 1.0, booleans, NumberTraits.None, rationale);
        }

        if (!hasLeadingZeroText && TryNumber(raw, nonBlank, rationale, out var numbers, out var dataType, out var traits))
        {
            return new InferredColumn(name, dataType, 1.0, numbers, traits, rationale);
        }

        if (!hasLeadingZeroText && TryTemporal(raw, nonBlank, rationale, out var dates, out var isDateOnly))
        {
            return new InferredColumn(
                name,
                isDateOnly ? ColumnDataType.Date : ColumnDataType.DateTime,
                1.0,
                dates,
                NumberTraits.None,
                rationale);
        }

        if (hasLeadingZeroText)
        {
            rationale.Add("Values start with a leading zero, so the column was kept as text to avoid changing identifiers.");
        }
        else
        {
            var numericLooking = nonBlank.Count(i => ValueCoercion.TryDecimal(raw[i], out _, out _));
            var dateLooking = nonBlank.Count(i => raw[i] is string s && ValueCoercion.TryParseDate(s, out _));
            if (numericLooking > 0 || dateLooking > 0)
            {
                rationale.Add(
                    $"{numericLooking} value(s) look numeric and {dateLooking} look like dates, but not all values share a format; the column was kept as text rather than guessing.");
            }
            else
            {
                rationale.Add("All values are text.");
            }
        }

        var values = raw.Select(v => ValueCoercion.IsBlank(v) ? null : (object?)ValueCoercion.AsText(v)).ToArray();
        return new InferredColumn(name, ColumnDataType.Text, 1.0, values, NumberTraits.None, rationale);
    }

    private static bool TryBoolean(object?[] raw, List<int> nonBlank, List<string> rationale, out object?[] values)
    {
        var result = new object?[raw.Length];
        foreach (var i in nonBlank)
        {
            if (!ValueCoercion.TryBoolean(raw[i], out var b))
            {
                values = [];
                return false;
            }

            result[i] = b;
        }

        rationale.Add("Every non-blank value is a recognised boolean (true/false, yes/no).");
        values = result;
        return true;
    }

    private static bool TryNumber(
        object?[] raw,
        List<int> nonBlank,
        List<string> rationale,
        out object?[] values,
        out ColumnDataType dataType,
        out NumberTraits traits)
    {
        values = new object?[raw.Length];
        var allIntegral = true;
        var currency = false;
        var percent = false;
        var grouped = false;

        foreach (var i in nonBlank)
        {
            if (!ValueCoercion.TryDecimal(raw[i], out var number, out var cellTraits))
            {
                dataType = ColumnDataType.Text;
                traits = NumberTraits.None;
                return false;
            }

            if (number != decimal.Truncate(number))
            {
                allIntegral = false;
            }

            currency |= cellTraits.HasCurrencySymbol;
            percent |= cellTraits.HasPercentSign;
            grouped |= cellTraits.HasGroupSeparators;
            values[i] = number;
        }

        dataType = allIntegral ? ColumnDataType.Integer : ColumnDataType.Decimal;
        traits = new NumberTraits(currency, percent, grouped);

        var notes = new List<string> { allIntegral ? "All non-blank values are whole numbers." : "All non-blank values are numeric, including decimals." };
        if (currency)
        {
            notes.Add("Currency symbols were present and removed before parsing.");
        }

        if (percent)
        {
            notes.Add("Percentage values were converted to fractions (12% becomes 0.12).");
        }

        rationale.AddRange(notes);
        return true;
    }

    private static bool TryTemporal(
        object?[] raw,
        List<int> nonBlank,
        List<string> rationale,
        out object?[] values,
        out bool isDateOnly)
    {
        values = new object?[raw.Length];
        isDateOnly = true;

        foreach (var i in nonBlank)
        {
            if (!ValueCoercion.TryDate(raw[i], out var date))
            {
                return false;
            }

            if (date.TimeOfDay != TimeSpan.Zero)
            {
                isDateOnly = false;
            }

            values[i] = date;
        }

        rationale.Add(isDateOnly
            ? "All non-blank values are dates with no time component."
            : "All non-blank values are dates with a time component.");
        return true;
    }
}
