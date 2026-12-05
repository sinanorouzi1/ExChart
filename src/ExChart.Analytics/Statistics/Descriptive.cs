namespace ExChart.Analytics.Statistics;

/// <summary>Descriptive statistics with documented conventions (linear-interpolated percentiles,
/// sample standard deviation). All calculations are double precision on already-validated values.</summary>
public static class Descriptive
{
    public static double? Median(IReadOnlyList<double> sortedValues)
    {
        if (sortedValues.Count == 0)
        {
            return null;
        }

        var mid = sortedValues.Count / 2;
        return sortedValues.Count % 2 == 1
            ? sortedValues[mid]
            : (sortedValues[mid - 1] + sortedValues[mid]) / 2.0;
    }

    /// <summary>Percentile using linear interpolation between closest ranks (R-7 / Excel PERCENTILE.INC).</summary>
    public static double? Percentile(IReadOnlyList<double> sortedValues, double percentile)
    {
        if (sortedValues.Count == 0)
        {
            return null;
        }

        if (sortedValues.Count == 1)
        {
            return sortedValues[0];
        }

        var rank = (sortedValues.Count - 1) * percentile;
        var lower = (int)Math.Floor(rank);
        var upper = (int)Math.Ceiling(rank);
        if (lower == upper)
        {
            return sortedValues[lower];
        }

        var weight = rank - lower;
        return (sortedValues[lower] * (1 - weight)) + (sortedValues[upper] * weight);
    }

    public static double? SampleStandardDeviation(IReadOnlyList<double> values, double mean)
    {
        if (values.Count < 2)
        {
            return null;
        }

        var sumSquares = 0.0;
        foreach (var value in values)
        {
            var delta = value - mean;
            sumSquares += delta * delta;
        }

        return Math.Sqrt(sumSquares / (values.Count - 1));
    }

    public static double? Mean(IReadOnlyList<double> values)
    {
        if (values.Count == 0)
        {
            return null;
        }

        var total = 0.0;
        foreach (var value in values)
        {
            total += value;
        }

        return total / values.Count;
    }
}
