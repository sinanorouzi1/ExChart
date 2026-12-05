using ExChart.Analytics.Statistics;
using Xunit;

namespace ExChart.Analytics.Tests;

public sealed class StatisticsTests
{
    [Fact]
    public void MedianHandlesOddAndEvenCounts()
    {
        Assert.Equal(3, Descriptive.Median(new[] { 1.0, 3.0, 5.0 }));
        Assert.Equal(4, Descriptive.Median(new[] { 1.0, 3.0, 5.0, 7.0 }));
        Assert.Null(Descriptive.Median([]));
    }

    [Fact]
    public void PercentilesUseLinearInterpolation()
    {
        var values = new[] { 1.0, 2.0, 3.0, 4.0, 5.0 };

        Assert.Equal(1, Descriptive.Percentile(values, 0));
        Assert.Equal(2, Descriptive.Percentile(values, 0.25));
        Assert.Equal(3, Descriptive.Percentile(values, 0.5));
        Assert.Equal(5, Descriptive.Percentile(values, 1));
        Assert.Equal(5, Descriptive.Percentile([5.0], 0.9));
    }

    [Fact]
    public void SampleStandardDeviationNeedsTwoValues()
    {
        Assert.Null(Descriptive.SampleStandardDeviation([42.0], 42));

        var values = new[] { 2.0, 4.0, 4.0, 4.0, 5.0, 5.0, 7.0, 9.0 };
        var mean = Descriptive.Mean(values)!.Value;
        Assert.Equal(2.138, Math.Round(Descriptive.SampleStandardDeviation(values, mean)!.Value, 3));
    }
}
