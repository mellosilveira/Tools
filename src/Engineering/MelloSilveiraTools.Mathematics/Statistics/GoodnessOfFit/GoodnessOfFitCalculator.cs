using MelloSilveiraTools.Mathematics.Models;

namespace MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;

/// <inheritdoc cref="IGoodnessOfFitCalculator"/>
public sealed class GoodnessOfFitCalculator : IGoodnessOfFitCalculator
{
    /// <inheritdoc />
    public GoodnessOfFitMetrics Calculate(IReadOnlyList<double> observedValues, IReadOnlyList<double> predictedValues, int parameterCount)
    {
        int sampleCount = observedValues.Count;
        double sum = 0.0;
        for (int i = 0; i < sampleCount; i++)
            sum += observedValues[i];

        double mean = sum / sampleCount;
        double residualSumOfSquares = 0.0;
        double totalSumOfSquares = 0.0;

        for (int i = 0; i < sampleCount; i++)
        {
            double residual = observedValues[i] - predictedValues[i];
            residualSumOfSquares += residual * residual;

            double deviation = observedValues[i] - mean;
            totalSumOfSquares += deviation * deviation;
        }

        return CalculateFromResidualSumOfSquares(residualSumOfSquares, totalSumOfSquares, sampleCount, parameterCount);
    }

    /// <inheritdoc />
    public GoodnessOfFitMetrics CalculateFromResidualSumOfSquares(double residualSumOfSquares, double totalSumOfSquares, int sampleCount, int parameterCount)
    {
        double rSquared = totalSumOfSquares == 0.0
            ? (residualSumOfSquares == 0.0 ? 1.0 : 0.0)
            : 1.0 - (residualSumOfSquares / totalSumOfSquares);

        return CalculateFromRSquared(residualSumOfSquares, rSquared, sampleCount, parameterCount);
    }

    /// <inheritdoc />
    public GoodnessOfFitMetrics CalculateFromRSquared(double residualSumOfSquares, double rSquared, int sampleCount, int parameterCount)
    {
        double adjustedRSquared = 1.0 - ((1.0 - rSquared) * (sampleCount - 1) / (sampleCount - parameterCount));
        double mse = residualSumOfSquares / sampleCount;
        double rootMeanSquaredError = Math.Sqrt(mse);
        double effectiveMse = mse > MathematicConstants.Tolerance ? mse : MathematicConstants.Tolerance;
        double logLikelihoodTerm = sampleCount * Math.Log(effectiveMse);
        double aic = logLikelihoodTerm + (2.0 * parameterCount);
        double bic = logLikelihoodTerm + (parameterCount * Math.Log(sampleCount));

        return new GoodnessOfFitMetrics(adjustedRSquared, rootMeanSquaredError, aic, bic, residualSumOfSquares, sampleCount, parameterCount);
    }
}
