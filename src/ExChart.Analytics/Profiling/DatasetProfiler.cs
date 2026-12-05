using ExChart.Analytics.Inference;
using ExChart.Analytics.Ingestion;
using ExChart.Analytics.Statistics;
using ExChart.Domain.Data;

namespace ExChart.Analytics.Profiling;

/// <summary>Builds per-column and dataset-level profiles. Source values are never modified.</summary>
public static class DatasetProfiler
{
    public static DatasetProfile Profile(AnalyzedDataset dataset)
    {
        ArgumentNullException.ThrowIfNull(dataset);

        var profiles = new List<ColumnProfile>(dataset.Columns.Count);
        for (var i = 0; i < dataset.Columns.Count; i++)
        {
            profiles.Add(ProfileColumn(dataset.Columns[i], i, dataset.RowCount));
        }

        var duplicateRows = CountDuplicateRows(dataset, out var distinctRows);
        var issues = new List<DataQualityIssue>();
        var constantColumns = profiles.Count(p => p.NonNullCount > 0 && p.DistinctCount == 1);
        var mixedColumns = 0;
        var errorColumns = 0;

        foreach (var column in profiles)
        {
            if (column.NonNullCount == 0)
            {
                issues.Add(new DataQualityIssue(
                    "COLUMN_EMPTY", QualitySeverity.Error, $"Column '{column.Name}' is entirely empty.", column.Name));
                errorColumns++;
                continue;
            }

            if (column.NullPercent > 0.2)
            {
                issues.Add(new DataQualityIssue(
                    "COLUMN_MISSING",
                    QualitySeverity.Warning,
                    $"Column '{column.Name}' is missing {column.NullPercent:P1} of its values.",
                    column.Name));
            }

            if (column.DistinctCount == 1)
            {
                issues.Add(new DataQualityIssue(
                    "COLUMN_CONSTANT",
                    QualitySeverity.Info,
                    $"Column '{column.Name}' contains a single repeated value, so it cannot distinguish records.",
                    column.Name));
            }

            if (column.SemanticType == ColumnSemanticType.Identifier && column.DistinctCount < column.NonNullCount)
            {
                var repeats = column.NonNullCount - column.DistinctCount;
                if (SemanticHints.IsEntityKey(column.Name))
                {
                    // A customer or product key repeating across rows is a normal many-to-one relationship.
                    issues.Add(new DataQualityIssue(
                        "IDENTIFIER_REPEATS",
                        QualitySeverity.Info,
                        $"Entity key '{column.Name}' repeats across {repeats} row(s), which is expected for a many-to-one relationship.",
                        column.Name));
                }
                else
                {
                    issues.Add(new DataQualityIssue(
                        "IDENTIFIER_NOT_UNIQUE",
                        QualitySeverity.Warning,
                        $"Identifier column '{column.Name}' has {repeats} duplicate value(s).",
                        column.Name));
                }
            }

            if (column.DataType == ColumnDataType.Text && column.NonNullCount > 0)
            {
                var (numericLooking, dateLooking) = CountNearMissFormats(dataset, column.Index);
                if (numericLooking > 0 || dateLooking > 0)
                {
                    mixedColumns++;
                    issues.Add(new DataQualityIssue(
                        "COLUMN_MIXED_FORMATS",
                        QualitySeverity.Warning,
                        $"Column '{column.Name}' is stored as text but {numericLooking} value(s) look numeric and {dateLooking} look like dates.",
                        column.Name));
                }
            }

            if (column.Numeric is { Count: >= 8 } numeric && numeric.OutlierCount > 0)
            {
                var share = (double)numeric.OutlierCount / numeric.Count;
                if (share > 0.05)
                {
                    issues.Add(new DataQualityIssue(
                        "COLUMN_OUTLIERS",
                        QualitySeverity.Info,
                        $"Column '{column.Name}' has {numeric.OutlierCount} value(s) outside 1.5x the interquartile range.",
                        column.Name));
                }
            }
        }

        if (duplicateRows > 0)
        {
            issues.Add(new DataQualityIssue(
                "DUPLICATE_ROWS",
                QualitySeverity.Warning,
                $"{duplicateRows} row(s) are exact duplicates of an earlier row."));
        }

        if (!profiles.Any(p => p.IsMeasure))
        {
            issues.Add(new DataQualityIssue(
                "NO_MEASURES",
                QualitySeverity.Info,
                "No numeric measure column was detected, so only counts and distributions can be analysed."));
        }

        if (!profiles.Any(p => p.DataType is ColumnDataType.Date or ColumnDataType.DateTime))
        {
            issues.Add(new DataQualityIssue(
                "NO_TEMPORAL_DATA",
                QualitySeverity.Info,
                "No date column was detected, so trend and period comparisons are unavailable."));
        }

        var quality = QualityCalculator.Calculate(dataset, profiles, duplicateRows, constantColumns, mixedColumns, errorColumns, distinctRows);

        return new DatasetProfile(dataset.Name, dataset.RowCount, profiles.Count, duplicateRows, profiles, issues, quality);
    }

    private static ColumnProfile ProfileColumn(InferredColumn column, int index, int rowCount)
    {
        var nonNull = column.Values.Where(v => v is not null).ToList();
        var nullCount = rowCount - nonNull.Count;
        var distinct = new HashSet<string>(StringComparer.Ordinal);
        foreach (var value in nonNull)
        {
            distinct.Add(CanonicalKey(value));
        }

        var semantic = ResolveSemantic(column.DataType, column.Name, column.Values, distinct.Count, nonNull.Count, column.Traits);
        var topValues = BuildTopValues(column, nonNull);
        var numeric = column.DataType is ColumnDataType.Integer or ColumnDataType.Decimal
            ? BuildNumericSummary(nonNull)
            : null;
        var temporal = column.DataType is ColumnDataType.Date or ColumnDataType.DateTime
            ? BuildTemporalSummary(nonNull)
            : null;
        var samples = nonNull.Take(5).Select(ValueCoercion.AsText).ToList();

        return new ColumnProfile(
            column.Name,
            index,
            column.DataType,
            semantic,
            nonNull.Count,
            nullCount,
            distinct.Count,
            topValues,
            numeric,
            temporal,
            samples,
            column.Confidence);
    }

    private static ColumnSemanticType ResolveSemantic(
        ColumnDataType dataType,
        string name,
        IReadOnlyList<object?> values,
        int distinct,
        int nonNull,
        NumberTraits traits)
    {
        if (dataType is ColumnDataType.Date or ColumnDataType.DateTime)
        {
            return ColumnSemanticType.Temporal;
        }

        if (dataType == ColumnDataType.Boolean)
        {
            return ColumnSemanticType.Categorical;
        }

        var lookups = ValueCoercion.LooksLikeIdentifierName(name);
        if (dataType == ColumnDataType.Text)
        {
            if (lookups)
            {
                return ColumnSemanticType.Identifier;
            }

            if (SemanticHints.MentionsGeography(name) && distinct <= 500)
            {
                return ColumnSemanticType.Geographic;
            }

            return ColumnSemanticType.Categorical;
        }

        if (lookups)
        {
            return ColumnSemanticType.Identifier;
        }

        if (traits.HasPercentSign || SemanticHints.MentionsPercentage(name))
        {
            return ColumnSemanticType.Percentage;
        }

        if (traits.HasCurrencySymbol || SemanticHints.MentionsCurrency(name))
        {
            return ColumnSemanticType.Currency;
        }

        if (SemanticHints.MentionsQuantity(name))
        {
            return ColumnSemanticType.Quantity;
        }

        return ColumnSemanticType.None;
    }

    private static IReadOnlyList<TopValue> BuildTopValues(InferredColumn column, IReadOnlyList<object?> nonNull)
    {
        if (column.DataType is not (ColumnDataType.Text or ColumnDataType.Boolean) || nonNull.Count == 0)
        {
            return [];
        }

        var counts = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var value in nonNull)
        {
            var key = ValueCoercion.AsText(value);
            counts[key] = counts.GetValueOrDefault(key) + 1;
        }

        return counts
            .OrderByDescending(kv => kv.Value)
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Take(5)
            .Select(kv => new TopValue(kv.Key, kv.Value, (double)kv.Value / nonNull.Count))
            .ToList();
    }

    private static NumericSummary? BuildNumericSummary(IReadOnlyList<object?> nonNull)
    {
        if (nonNull.Count == 0)
        {
            return null;
        }

        var decimals = nonNull.OfType<decimal>().ToList();
        var doubles = decimals.Select(d => (double)d).Order().ToList();
        var mean = Descriptive.Mean(doubles);
        var p25 = Descriptive.Percentile(doubles, 0.25);
        var p75 = Descriptive.Percentile(doubles, 0.75);

        long outliers = 0;
        if (doubles.Count >= 4 && p25 is not null && p75 is not null)
        {
            var iqr = p75.Value - p25.Value;
            var lower = p25.Value - (1.5 * iqr);
            var upper = p75.Value + (1.5 * iqr);
            outliers = doubles.Count(d => d < lower || d > upper);
        }

        return new NumericSummary(
            decimals.Count,
            decimals.Min(),
            decimals.Max(),
            mean,
            Descriptive.Median(doubles),
            mean is null ? null : Descriptive.SampleStandardDeviation(doubles, mean.Value),
            p25,
            p75,
            decimals.Sum(),
            outliers);
    }

    private static TemporalSummary? BuildTemporalSummary(IReadOnlyList<object?> nonNull)
    {
        var dates = nonNull.OfType<DateTimeOffset>().ToList();
        if (dates.Count == 0)
        {
            return null;
        }

        var earliest = dates.Min();
        var latest = dates.Max();
        var distinctDays = dates.Select(d => d.UtcDateTime.Date).Distinct().Count();
        var span = (int)Math.Round((latest - earliest).TotalDays);

        return new TemporalSummary(earliest, latest, distinctDays, span);
    }

    private static (int NumericLooking, int DateLooking) CountNearMissFormats(AnalyzedDataset dataset, int columnIndex)
    {
        var column = dataset.Columns[columnIndex];
        var numeric = 0;
        var dates = 0;
        for (var r = 0; r < dataset.RowCount; r++)
        {
            var value = column.Values[r];
            if (value is not string text || string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            if (ValueCoercion.TryDecimal(text, out _, out _))
            {
                numeric++;
            }
            else if (ValueCoercion.TryParseDate(text, out _))
            {
                dates++;
            }
        }

        return (numeric, dates);
    }

    private static long CountDuplicateRows(AnalyzedDataset dataset, out long distinctRows)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var r = 0; r < dataset.RowCount; r++)
        {
            var parts = new string[dataset.Columns.Count];
            for (var c = 0; c < dataset.Columns.Count; c++)
            {
                parts[c] = CanonicalKey(dataset.Columns[c].Values[r]);
            }

            seen.Add(string.Join('\u001f', parts));
        }

        distinctRows = seen.Count;
        return dataset.RowCount - distinctRows;
    }

    internal static string CanonicalKey(object? value) => value switch
    {
        null => string.Empty,
        DateTimeOffset date => date.UtcDateTime.ToString("O"),
        decimal number => ValueCoercion.FormatNumber(number),
        bool flag => flag ? "true" : "false",
        _ => ValueCoercion.AsText(value),
    };
}
