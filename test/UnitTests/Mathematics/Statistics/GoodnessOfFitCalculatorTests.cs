using MelloSilveiraTools.Mathematics.Statistics;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;

namespace UnitTests.Mathematics.Statistics;

/// <summary>
/// Unit tests for <see cref="GoodnessOfFitCalculator"/> verifying RSS, TSS, R², Adjusted R², RMSE, AIC, and BIC computations.
/// </summary>
public sealed class GoodnessOfFitCalculatorTests
{
    private readonly GoodnessOfFitCalculator _calculator = new(new StatisticsCalculator());

    [Fact]
    public void Calculate_ComputesExactAdjustedRSquaredRootMeanSquaredErrorAicAndBic()
    {
        double[] observed = [1.0, 2.0, 3.0, 4.0];
        double[] predicted = [1.1, 1.9, 3.2, 3.8];

        GoodnessOfFitMetrics result = _calculator.Calculate(observed, predicted, parameterCount: 2);

        double expectedRss = (0.1 * 0.1) + (0.1 * 0.1) + (0.2 * 0.2) + (0.2 * 0.2);
        double expectedTss = 5.0;
        double expectedRSquared = 1.0 - (expectedRss / expectedTss);
        double expectedAdjustedRSquared = 1.0 - ((1.0 - expectedRSquared) * (4 - 1) / (4 - 2));
        double expectedMse = expectedRss / 4.0;
        double expectedRmse = Math.Sqrt(expectedMse);
        double expectedAic = (4.0 * Math.Log(expectedMse)) + (2.0 * 2);
        double expectedBic = (4.0 * Math.Log(expectedMse)) + (2 * Math.Log(4.0));

        Assert.Equal(expectedRss, result.ResidualSumOfSquares, 12);
        Assert.Equal(expectedTss, result.TotalSumOfSquares, 12);
        Assert.Equal(expectedRSquared, result.RSquared, 12);
        Assert.Equal(expectedAdjustedRSquared, result.AdjustedRSquared, 12);
        Assert.Equal(expectedRmse, result.RootMeanSquaredError, 12);
        Assert.Equal(expectedAic, result.Aic, 12);
        Assert.Equal(expectedBic, result.Bic, 12);
        Assert.Equal(4, result.SampleCount);
        Assert.Equal(2, result.ParameterCount);
    }

    [Fact]
    public void CalculateFromResidualSumOfSquares_HandlesConstantObservedSignalAndPerfectFit()
    {
        GoodnessOfFitMetrics perfect = _calculator.CalculateFromResidualSumOfSquares(0.0, 0.0, sampleCount: 5, parameterCount: 1);
        Assert.Equal(1.0, perfect.RSquared);
        Assert.Equal(0.0, perfect.TotalSumOfSquares);
        Assert.Equal(1.0, perfect.AdjustedRSquared);
        Assert.Equal(0.0, perfect.RootMeanSquaredError);
        Assert.True(double.IsFinite(perfect.Aic));
        Assert.True(double.IsFinite(perfect.Bic));

        GoodnessOfFitMetrics imperfect = _calculator.CalculateFromResidualSumOfSquares(2.0, 0.0, sampleCount: 5, parameterCount: 1);
        Assert.Equal(0.0, imperfect.RSquared);
        Assert.Equal(0.0, imperfect.AdjustedRSquared);
    }

    [Fact]
    public void CalculateRSquared_DoesNotClampNegativeValuesAndAppliesTolerance()
    {
        GoodnessOfFitMetrics negative = _calculator.CalculateFromResidualSumOfSquares(residualSumOfSquares: 15.0, totalSumOfSquares: 10.0, sampleCount: 5, parameterCount: 1);
        Assert.Equal(-0.5, negative.RSquared, 12);

        GoodnessOfFitMetrics nearZeroPerfect = _calculator.CalculateFromResidualSumOfSquares(residualSumOfSquares: 1e-16, totalSumOfSquares: 1e-16, sampleCount: 5, parameterCount: 1);
        Assert.Equal(1.0, nearZeroPerfect.RSquared);

        GoodnessOfFitMetrics nearZeroImperfect = _calculator.CalculateFromResidualSumOfSquares(residualSumOfSquares: 1e-12, totalSumOfSquares: 1e-16, sampleCount: 5, parameterCount: 1);
        Assert.Equal(0.0, nearZeroImperfect.RSquared);

        double[] observed = [1.0, 2.0, 3.0];
        double[] predicted = [10.0, 20.0, 30.0];
        double rss = _calculator.CalculateResidualSumOfSquares(observed, predicted, static (p, i) => p[i]);
        GoodnessOfFitMetrics fromObserved = _calculator.CalculateFromResidualSumOfSquares(rss, observed, parameterCount: 1);
        Assert.Equal(1134.0, rss, 12);
        Assert.Equal(2.0, fromObserved.TotalSumOfSquares, 12);
        Assert.Equal(1.0 - (1134.0 / 2.0), fromObserved.RSquared, 12);
        Assert.Equal(observed.Length, fromObserved.SampleCount);
        Assert.Equal(1, fromObserved.ParameterCount);
    }

    [Fact]
    public void StatelessCallbackOverloads_MatchArrayOverloadsExactly()
    {
        double[] observed = [1.0, 2.0, 3.0, 4.0];
        double[] predicted = [1.1, 1.9, 3.2, 3.8];

        GoodnessOfFitMetrics expected = _calculator.Calculate(observed, predicted, parameterCount: 2);
        GoodnessOfFitMetrics actual = _calculator.Calculate(observed, predicted, static (p, i) => p[i], parameterCount: 2);
        double actualRss = _calculator.CalculateResidualSumOfSquares(observed, predicted, static (p, i) => p[i]);

        Assert.Equal(expected, actual);
        Assert.Equal(expected.ResidualSumOfSquares, actualRss, 12);
    }
}
