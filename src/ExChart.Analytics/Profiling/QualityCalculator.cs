using System.Globalization;
using ExChart.Analytics.Inference;
using ExChart.Domain.Data;

namespace ExChart.Analytics.Profiling;

/// <summary>
/// Fixed, disclosed data-quality methodology. The score is a diagnostic summary, not a certification.
/// Every deduction is recorded with the measured value that produced it.
/// </summary>
internal static class QualityCalculator
{
    public static DataQualityScore Calculate(
        AnalyzedDataset dataset,
        IReadOnlyList<ColumnProfile> columns,
        long duplicateRows,
        int constantColumns,
        int mixedColumns,
        int errorColumns,
        long distinctRows)
    {
        var methodology = new List<string>();
        var totalCells = (long)dataset.RowCount * columns.Count;
        var missingCells = columns.Sum(c => c.NullCount);
        var missingShare = totalCells == 0 ? 0 : (double)missingCells / totalCells;
        var duplicateShare = dataset.RowCount == 0 ? 0 : (double)duplicateRows / dataset.RowCount;

        var score = 100.0;

        var missingPenalty = missingShare * 40.0;
        score -= missingPenalty;
        methodology.Add(
            $"Missing cells: {Percent(missingShare)} of {totalCells.ToString("N0", CultureInfo.InvariantCulture)} cells ({missingPenalty:0.0} point deduction, weighted 40).");

        var duplicatePenalty = duplicateShare * 20.0;
        score -= duplicatePenalty;
        methodology.Add(
            $"Duplicate rows: {duplicateRows.ToString("N0", CultureInfo.InvariantCulture)} of {dataset.RowCount.ToString("N0", CultureInfo.InvariantCulture)} rows are exact duplicates ({duplicatePenalty:0.0} point deduction, weighted 20). {distinctRows.ToString("N0", CultureInfo.InvariantCulture)} distinct row(s) remain.");

        var constantPenalty = Math.Min(10, constantColumns * 2);
        score -= constantPenalty;
        methodology.Add($"Single-value columns: {constantColumns} ({constantPenalty:0.0} point deduction, 2 each, capped at 10).");

        var mixedPenalty = Math.Min(12, mixedColumns * 3);
        score -= mixedPenalty;
        methodology.Add($"Columns with mixed formats: {mixedColumns} ({mixedPenalty:0.0} point deduction, 3 each, capped at 12).");

        var errorPenalty = Math.Min(12, errorColumns * 4);
        score -= errorPenalty;
        methodology.Add($"Empty columns: {errorColumns} ({errorPenalty:0.0} point deduction, 4 each, capped at 12).");

        var final = (int)Math.Round(Math.Clamp(score, 0, 100), MidpointRounding.AwayFromZero);
        methodology.Add($"Final score = 100 minus deductions, clamped to 0-100: {final}.");
        return new DataQualityScore(final, methodology);
    }

    private static string Percent(double value) =>
        (value * 100).ToString("0.0", CultureInfo.InvariantCulture) + "%";
}
