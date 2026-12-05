using System.Globalization;
using System.Text;

namespace ExChart.Analytics.Ingestion;

/// <summary>
/// RFC 4180 style CSV reader with delimiter detection. The reader is deliberately strict:
/// unterminated quotes are an error rather than a silent guess, and every row is returned
/// with the same field count so downstream inference never sees ragged data by accident.
/// </summary>
internal static class CsvReader
{
    private static readonly char[] CandidateDelimiters = [',', ';', '\t', '|'];

    public static IReadOnlyList<object?[]> Read(Stream stream)
    {
        using var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, leaveOpen: true);
        var text = reader.ReadToEnd();
        if (text.Length > 0 && text[0] == '\uFEFF')
        {
            text = text[1..];
        }

        var delimiter = DetectDelimiter(text);
        var records = Parse(text, delimiter);

        var width = records.Count == 0 ? 0 : records.Max(r => r.Count);
        if (width == 0)
        {
            return [];
        }

        var rows = new List<object?[]>(records.Count);
        foreach (var record in records)
        {
            var row = new object?[width];
            for (var i = 0; i < width; i++)
            {
                var value = i < record.Count ? record[i] : null;
                row[i] = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
            }

            rows.Add(row);
        }

        return rows;
    }

    private static char DetectDelimiter(string text)
    {
        var sample = text.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(l => l.TrimEnd('\r'))
            .Where(l => l.Trim().Length > 0)
            .Take(10)
            .ToArray();

        if (sample.Length == 0)
        {
            return ',';
        }

        var best = ',';
        var bestScore = -1;
        foreach (var candidate in CandidateDelimiters)
        {
            var counts = sample.Select(line => CountUnquoted(line, candidate)).ToArray();
            var first = counts[0];
            if (first < 1)
            {
                continue;
            }

            var consistent = counts.Count(c => c == first);
            var score = first * 10 + consistent;
            if (score > bestScore)
            {
                bestScore = score;
                best = candidate;
            }
        }

        return best;
    }

    private static int CountUnquoted(string line, char delimiter)
    {
        var inQuotes = false;
        var count = 0;
        foreach (var c in line)
        {
            if (c == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (c == delimiter && !inQuotes)
            {
                count++;
            }
        }

        return count;
    }

    private static List<List<string>> Parse(string text, char delimiter)
    {
        var records = new List<List<string>>();
        var record = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }

                continue;
            }

            if (c == '"' && field.Length == 0)
            {
                inQuotes = true;
            }
            else if (c == delimiter)
            {
                record.Add(field.ToString());
                field.Clear();
            }
            else if (c == '\r')
            {
                // handled by the \n branch (normalizes CRLF)
            }
            else if (c == '\n')
            {
                record.Add(field.ToString());
                field.Clear();
                records.Add(record);
                record = [];
            }
            else
            {
                field.Append(c);
            }
        }

        if (inQuotes)
        {
            throw new IngestionException("The CSV file contains an unterminated quoted value.");
        }

        if (field.Length > 0 || record.Count > 0)
        {
            record.Add(field.ToString());
            records.Add(record);
        }

        return records;
    }
}
