namespace ExChart.Analytics.Ingestion;

public sealed record DetectedTable(
    string SheetName,
    int HeaderRowIndex,
    IReadOnlyList<string> Headers,
    IReadOnlyList<object?[]> Rows,
    double HeaderConfidence,
    IReadOnlyList<string> Notes);

/// <summary>
/// Finds the header row and the usable data range. The heuristic is intentionally simple and
/// explainable: a header row is textual, mostly unique, and followed by rows whose columns are
/// type-consistent. When confidence is too low we fall back to synthetic column names and say so.
/// </summary>
public static class TableDetector
{
    private const int HeaderSearchDepth = 20;
    private const int SampleRowsBelowHeader = 6;
    private const double MinimumHeaderScore = 0.60;

    public static DetectedTable Detect(TabularSheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);

        var notes = new List<string>();
        var nonEmptyRows = sheet.Rows.Where(r => r.Any(v => !ValueCoercion.IsBlank(v))).ToList();
        var skippedBlankRows = sheet.Rows.Count - nonEmptyRows.Count;
        if (skippedBlankRows > 0)
        {
            notes.Add($"Skipped {skippedBlankRows} empty row(s).");
        }

        if (nonEmptyRows.Count == 0)
        {
            notes.Add("The worksheet is empty.");
            return new DetectedTable(sheet.Name, -1, [], [], 0, notes);
        }

        var width = nonEmptyRows.Max(r => LastNonBlankIndex(r) + 1);
        var trimmedColumns = nonEmptyRows.Max(r => r.Length) - width;
        if (trimmedColumns > 0)
        {
            notes.Add($"Ignored {trimmedColumns} empty trailing column(s).");
        }

        if (nonEmptyRows.Count == 1)
        {
            // A single text row is a header with no data behind it, not a one-row dataset.
            var onlyRow = nonEmptyRows[0];
            var nonBlank = 0;
            var textLike = 0;
            for (var c = 0; c < width; c++)
            {
                var value = c < onlyRow.Length ? onlyRow[c] : null;
                if (ValueCoercion.IsBlank(value))
                {
                    continue;
                }

                nonBlank++;
                if (LooksLikeHeaderText(value))
                {
                    textLike++;
                }
            }

            if (nonBlank >= 2 && textLike == nonBlank)
            {
                notes.Add("Only a header row was found; the worksheet has no data rows.");
                var onlyHeaders = BuildHeaders(onlyRow, width, notes);
                return new DetectedTable(sheet.Name, 0, onlyHeaders, [], 0.60, notes);
            }
        }

        var best = FindHeaderRow(nonEmptyRows, width);
        if (best is null)
        {
            notes.Add("No clear header row was detected, so columns were named Column 1..N and the first row was treated as data.");
            var headers = Enumerable.Range(1, width).Select(i => $"Column {i}").ToArray();
            var rows = nonEmptyRows.Select(r => Pad(r, width)).ToList();
            return new DetectedTable(sheet.Name, -1, headers, rows, 0.30, notes);
        }

        var (headerIndex, score) = best.Value;
        var headerNames = BuildHeaders(nonEmptyRows[headerIndex], width, notes);
        var dataRows = new List<object?[]>(nonEmptyRows.Count - headerIndex - 1);
        for (var i = headerIndex + 1; i < nonEmptyRows.Count; i++)
        {
            dataRows.Add(Pad(nonEmptyRows[i], width));
        }

        if (score < 0.80)
        {
            notes.Add($"Header detection confidence is {score:P0}; verify that row {headerIndex + 1} is the header row.");
        }

        return new DetectedTable(sheet.Name, headerIndex, headerNames, dataRows, score, notes);
    }

    private static (int Index, double Score)? FindHeaderRow(IReadOnlyList<object?[]> rows, int width)
    {
        if (rows.Count < 2 || width == 0)
        {
            return null;
        }

        var limit = Math.Min(HeaderSearchDepth, rows.Count - 1);
        (int Index, double Score)? best = null;

        for (var i = 0; i < limit; i++)
        {
            var row = rows[i];
            var nonBlank = 0;
            var textLike = 0;
            for (var c = 0; c < width; c++)
            {
                var value = c < row.Length ? row[c] : null;
                if (ValueCoercion.IsBlank(value))
                {
                    continue;
                }

                nonBlank++;
                if (LooksLikeHeaderText(value))
                {
                    textLike++;
                }
            }

            if (nonBlank < 2 && width > 1)
            {
                continue;
            }

            var textRatio = (double)textLike / nonBlank;
            if (textRatio < 0.5)
            {
                // Header names are text; a mostly numeric first row is data, not a header.
                continue;
            }

            var uniqueRatio = (double)DistinctHeaders(row, width) / nonBlank;
            var dominance = TypeDominanceBelow(rows, i, width, Math.Min(SampleRowsBelowHeader, rows.Count - i - 1));
            var coverage = nonBlank >= Math.Ceiling(width * 0.6) ? 1.0 : 0.0;
            var score = (0.40 * textRatio) + (0.30 * dominance) + (0.20 * uniqueRatio) + (0.10 * coverage);

            if (score >= MinimumHeaderScore && (best is null || score > best.Value.Score))
            {
                best = (i, score);
            }
        }

        return best;
    }

    private static int DistinctHeaders(object?[] row, int width)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var c = 0; c < width; c++)
        {
            var value = c < row.Length ? row[c] : null;
            if (!ValueCoercion.IsBlank(value))
            {
                seen.Add(ValueCoercion.AsText(value));
            }
        }

        return seen.Count;
    }

    private static double TypeDominanceBelow(IReadOnlyList<object?[]> rows, int headerIndex, int width, int sampleCount)
    {
        if (sampleCount <= 0)
        {
            return 0;
        }

        var total = 0.0;
        var columns = 0;
        for (var c = 0; c < width; c++)
        {
            var counts = new Dictionary<CoarseKind, int>();
            for (var r = headerIndex + 1; r <= headerIndex + sampleCount && r < rows.Count; r++)
            {
                var value = c < rows[r].Length ? rows[r][c] : null;
                if (ValueCoercion.IsBlank(value))
                {
                    continue;
                }

                var kind = Classify(value);
                counts[kind] = counts.GetValueOrDefault(kind) + 1;
            }

            var present = counts.Values.Sum();
            if (present == 0)
            {
                continue;
            }

            total += (double)counts.Values.Max() / present;
            columns++;
        }

        return columns == 0 ? 0 : total / columns;
    }

    private enum CoarseKind
    {
        Number,
        Date,
        Boolean,
        Text,
    }

    private static CoarseKind Classify(object? value)
    {
        if (ValueCoercion.TryBoolean(value, out _))
        {
            return CoarseKind.Boolean;
        }

        if (ValueCoercion.TryDecimal(value, out _, out _))
        {
            return CoarseKind.Number;
        }

        if (value is string s && ValueCoercion.TryParseDate(s, out _))
        {
            return CoarseKind.Date;
        }

        return CoarseKind.Text;
    }

    private static bool LooksLikeHeaderText(object? value)
    {
        if (value is not string s)
        {
            return false;
        }

        if (ValueCoercion.TryDecimal(s, out _, out _) || ValueCoercion.TryParseDate(s, out _))
        {
            return false;
        }

        return s.Trim().Length > 0;
    }

    private static int LastNonBlankIndex(object?[] row)
    {
        for (var i = row.Length - 1; i >= 0; i--)
        {
            if (!ValueCoercion.IsBlank(row[i]))
            {
                return i;
            }
        }

        return -1;
    }

    private static object?[] Pad(object?[] row, int width)
    {
        if (row.Length == width)
        {
            return row;
        }

        var padded = new object?[width];
        Array.Copy(row, padded, Math.Min(row.Length, width));
        return padded;
    }

    private static IReadOnlyList<string> BuildHeaders(object?[] headerRow, int width, List<string> notes)
    {
        var names = new List<string>(width);
        var used = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var renamed = 0;

        for (var i = 0; i < width; i++)
        {
            var raw = i < headerRow.Length ? ValueCoercion.AsText(headerRow[i]) : string.Empty;
            var name = raw.Length == 0 ? $"Column {i + 1}" : raw;
            if (used.TryGetValue(name, out var count))
            {
                used[name] = count + 1;
                name = $"{name} ({count + 1})";
                renamed++;
            }
            else
            {
                used[name] = 1;
            }

            names.Add(name);
        }

        if (renamed > 0)
        {
            notes.Add($"Renamed {renamed} duplicate column header(s) to keep names unique.");
        }

        return names;
    }
}
