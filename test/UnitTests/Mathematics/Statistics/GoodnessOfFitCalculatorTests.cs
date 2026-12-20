using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;

namespace UnitTests.Mathematics.Statistics;

/// <summary>
/// Unit tests for <see cref="GoodnessOfFitCalculator"/> verifying Adjusted R², RMSE, AIC, and BIC computations.
/// </summary>
public sealed class GoodnessOfFitCalculatorTests
{
    private readonly GoodnessOfFitCalculator _calculator = new();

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
        Assert.Equal(1.0, perfect.AdjustedRSquared);
        Assert.Equal(0.0, perfect.RootMeanSquaredError);
        Assert.True(double.IsFinite(perfect.Aic));
        Assert.True(double.IsFinite(perfect.Bic));

        GoodnessOfFitMetrics imperfect = _calculator.CalculateFromResidualSumOfSquares(2.0, 0.0, sampleCount: 5, parameterCount: 1);
        Assert.Equal(0.0, imperfect.AdjustedRSquared);
    }

    [Fact]
    public void CalculateFromRSquared_ComputesExpectedAdjustedRSquared()
    {
        GoodnessOfFitMetrics metrics = _calculator.CalculateFromRSquared(0.5, 0.90, sampleCount: 10, parameterCount: 3);
        double expectedAdjusted = 1.0 - ((1.0 - 0.90) * 9.0 / 7.0);
        Assert.Equal(expectedAdjusted, metrics.AdjustedRSquared, 12);
        Assert.Equal(Math.Sqrt(0.5 / 10.0), metrics.RootMeanSquaredError, 12);
        Assert.True(double.IsFinite(metrics.Aic));
        Assert.True(double.IsFinite(metrics.Bic));
    }
}
