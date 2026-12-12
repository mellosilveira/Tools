namespace MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;

/// <summary>
/// Calculates goodness-of-fit and information-criterion metrics (<c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, and <c>BIC</c>)
/// evaluating model predictions against observed experimental datasets.
/// </summary>
public interface IGoodnessOfFitCalculator
{
    /// <summary>
    /// Computes <c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, and <c>BIC</c> directly from observed and predicted data arrays.
    /// </summary>
    /// <param name="observedValues">Observed experimental values (<c>yᵢ</c>).</param>
    /// <param name="predictedValues">Model-predicted values (<c>ŷᵢ</c>).</param>
    /// <param name="parameterCount">Number of fitted free model parameters (<c>k</c>).</param>
    /// <returns>Computed <see cref="GoodnessOfFitMetrics"/> containing all goodness-of-fit and information-criterion metrics.</returns>
    GoodnessOfFitMetrics Calculate(IReadOnlyList<double> observedValues, IReadOnlyList<double> predictedValues, int parameterCount);

    /// <summary>
    /// Computes <c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, and <c>BIC</c> from pre-accumulated residual sum of squares (<c>RSS</c>) and total sum of squares (<c>TSS</c>).
    /// </summary>
    /// <param name="residualSumOfSquares">Residual sum of squares (<c>RSS = ∑(yᵢ - ŷᵢ)²</c>).</param>
    /// <param name="totalSumOfSquares">Total sum of squares (<c>TSS = ∑(yᵢ - ȳ)²</c>).</param>
    /// <param name="sampleCount">Total number of observations (<c>n</c>).</param>
    /// <param name="parameterCount">Number of fitted free model parameters (<c>k</c>).</param>
    /// <returns>Computed <see cref="GoodnessOfFitMetrics"/> containing all goodness-of-fit and information-criterion metrics.</returns>
    GoodnessOfFitMetrics CalculateFromResidualSumOfSquares(double residualSumOfSquares, double totalSumOfSquares, int sampleCount, int parameterCount);

    /// <summary>
    /// Computes <c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, and <c>BIC</c> from pre-computed <c>RSS</c> and coefficient of determination (<c>R²</c>).
    /// </summary>
    /// <param name="residualSumOfSquares">Residual sum of squares (<c>RSS = ∑(yᵢ - ŷᵢ)²</c>).</param>
    /// <param name="rSquared">Pre-computed coefficient of determination (<c>R²</c>).</param>
    /// <param name="sampleCount">Total number of observations (<c>n</c>).</param>
    /// <param name="parameterCount">Number of fitted free model parameters (<c>k</c>).</param>
    /// <returns>Computed <see cref="GoodnessOfFitMetrics"/> containing all goodness-of-fit and information-criterion metrics.</returns>
    GoodnessOfFitMetrics CalculateFromRSquared(double residualSumOfSquares, double rSquared, int sampleCount, int parameterCount);
}
