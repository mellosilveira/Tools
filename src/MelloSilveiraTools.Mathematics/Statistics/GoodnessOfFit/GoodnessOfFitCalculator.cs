using MelloSilveiraTools.Mathematics.Models;

namespace MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;

/// <inheritdoc cref="IGoodnessOfFitCalculator"/>
/// <param name="statisticsCalculator">Calculator used to compute total sum of squares (<c>TSS</c>).</param>
public sealed class GoodnessOfFitCalculator(IStatisticsCalculator statisticsCalculator) : IGoodnessOfFitCalculator
{
    private const double SumOfSquaresTolerance = 1e-15;

    /// <inheritdoc />
    public double CalculateResidualSumOfSquares<TState>(ReadOnlyMemory<double> observedValues, TState state, Func<TState, int, double> predictAt)
    {
        ReadOnlySpan<double> span = observedValues.Span;
        double residualSumOfSquares = 0.0;
        for (int i = 0; i < span.Length; i++)
        {
            double residual = span[i] - predictAt(state, i);
            residualSumOfSquares += residual * residual;
        }

        return residualSumOfSquares;
    }

    /// <inheritdoc />
    public GoodnessOfFitMetrics Calculate(ReadOnlyMemory<double> observedValues, ReadOnlyMemory<double> predictedValues, int parameterCount) => Calculate(observedValues, predictedValues, static (predicted, i) => predicted.Span[i], parameterCount);

    /// <inheritdoc />
    public GoodnessOfFitMetrics Calculate<TState>(ReadOnlyMemory<double> observedValues, TState state, Func<TState, int, double> predictAt, int parameterCount)
    {
        (double residualSumOfSquares, double totalSumOfSquares) = ComputeSumsOfSquares(observedValues, state, predictAt);
        return CalculateFromResidualSumOfSquares(residualSumOfSquares, totalSumOfSquares, observedValues.Length, parameterCount);
    }

    /// <inheritdoc />
    public GoodnessOfFitMetrics CalculateFromResidualSumOfSquares(double residualSumOfSquares, ReadOnlyMemory<double> observedValues, int parameterCount, double tolerance = MathematicConstants.Tolerance)
    {
        double totalSumOfSquares = statisticsCalculator.CalculateTotalSumOfSquares(observedValues);
        return CalculateFromResidualSumOfSquares(residualSumOfSquares, totalSumOfSquares, observedValues.Length, parameterCount, tolerance);
    }

    /// <inheritdoc />
    public GoodnessOfFitMetrics CalculateFromResidualSumOfSquares(double residualSumOfSquares, double totalSumOfSquares, int sampleCount, int parameterCount, double tolerance = MathematicConstants.Tolerance)
    {
        double rSquared = CalculateRSquared(residualSumOfSquares, totalSumOfSquares);
        double adjustedRSquared = 1.0 - ((1.0 - rSquared) * (sampleCount - 1) / (sampleCount - parameterCount));
        double mse = residualSumOfSquares / sampleCount;
        double rootMeanSquaredError = Math.Sqrt(mse);
        double effectiveMse = mse > tolerance ? mse : tolerance;
        double logLikelihoodTerm = sampleCount * Math.Log(effectiveMse);
        double aic = logLikelihoodTerm + (2.0 * parameterCount);
        double bic = logLikelihoodTerm + (parameterCount * Math.Log(sampleCount));

        return new GoodnessOfFitMetrics(rSquared, adjustedRSquared, rootMeanSquaredError, aic, bic, residualSumOfSquares, totalSumOfSquares, sampleCount, parameterCount);
    }

    private static double CalculateRSquared(double residualSumOfSquares, double totalSumOfSquares) => totalSumOfSquares <= SumOfSquaresTolerance
        ? (residualSumOfSquares <= SumOfSquaresTolerance ? 1.0 : 0.0)
        : 1.0 - (residualSumOfSquares / totalSumOfSquares);

    private (double ResidualSumOfSquares, double TotalSumOfSquares) ComputeSumsOfSquares<TState>(ReadOnlyMemory<double> observedValues, TState state, Func<TState, int, double> predictAt)
    {
        ReadOnlySpan<double> span = observedValues.Span;
        int sampleCount = span.Length;
        double mean = statisticsCalculator.CalculateMean(observedValues);
        double residualSumOfSquares = 0.0;
        double totalSumOfSquares = 0.0;

        for (int i = 0; i < sampleCount; i++)
        {
            double observed = span[i];
            double residual = observed - predictAt(state, i);
            residualSumOfSquares += residual * residual;

            double deviation = observed - mean;
            totalSumOfSquares += deviation * deviation;
        }

        return (residualSumOfSquares, totalSumOfSquares);
    }
}
