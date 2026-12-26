using MelloSilveiraTools.Mathematics.Models;

namespace MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;

/// <summary>
/// Calculates goodness-of-fit and information-criterion metrics (<c>RSS</c>, <c>R²</c>, <c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, and <c>BIC</c>)
/// evaluating model predictions against observed experimental datasets.
/// </summary>
public interface IGoodnessOfFitCalculator
{
    /// <summary>
    /// Computes the residual sum of squares (<c>RSS = ∑(yᵢ - ŷᵢ)²</c>) by evaluating predictions on the fly via a stateless callback,
    /// avoiding temporary <c>predicted[]</c> array allocations.
    /// </summary>
    /// <typeparam name="TState">Explicit value or reference state passed to <paramref name="predictAt"/> to avoid closure allocations.</typeparam>
    /// <param name="observedValues">Observed experimental values (<c>yᵢ</c>).</param>
    /// <param name="state">State forwarded to <paramref name="predictAt"/>.</param>
    /// <param name="predictAt">Callback returning the predicted value (<c>ŷᵢ</c>) at index <c>i</c>.</param>
    /// <returns>The residual sum of squares (<c>RSS</c>).</returns>
    double CalculateResidualSumOfSquares<TState>(ReadOnlyMemory<double> observedValues, TState state, Func<TState, int, double> predictAt);

    /// <summary>
    /// Computes <c>R²</c>, <c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, <c>BIC</c>, <c>RSS</c>, and <c>TSS</c> directly from observed and predicted data arrays.
    /// </summary>
    /// <param name="observedValues">Observed experimental values (<c>yᵢ</c>).</param>
    /// <param name="predictedValues">Model-predicted values (<c>ŷᵢ</c>).</param>
    /// <param name="parameterCount">Number of fitted free model parameters (<c>k</c>).</param>
    /// <returns>Computed <see cref="GoodnessOfFitMetrics"/> containing all goodness-of-fit and information-criterion metrics.</returns>
    GoodnessOfFitMetrics Calculate(ReadOnlyMemory<double> observedValues, ReadOnlyMemory<double> predictedValues, int parameterCount);

    /// <summary>
    /// Computes <c>R²</c>, <c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, <c>BIC</c>, <c>RSS</c>, and <c>TSS</c> in two passes
    /// by evaluating predictions on the fly via a stateless callback, avoiding temporary <c>predicted[]</c> array allocations.
    /// </summary>
    /// <typeparam name="TState">Explicit value or reference state passed to <paramref name="predictAt"/> to avoid closure allocations.</typeparam>
    /// <param name="observedValues">Observed experimental values (<c>yᵢ</c>).</param>
    /// <param name="state">State forwarded to <paramref name="predictAt"/>.</param>
    /// <param name="predictAt">Callback returning the predicted value (<c>ŷᵢ</c>) at index <c>i</c>.</param>
    /// <param name="parameterCount">Number of fitted free model parameters (<c>k</c>).</param>
    /// <returns>Computed <see cref="GoodnessOfFitMetrics"/> containing all goodness-of-fit and information-criterion metrics.</returns>
    GoodnessOfFitMetrics Calculate<TState>(ReadOnlyMemory<double> observedValues, TState state, Func<TState, int, double> predictAt, int parameterCount);

    /// <summary>
    /// Computes <c>R²</c>, <c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, <c>BIC</c>, <c>RSS</c>, and <c>TSS</c> from pre-accumulated residual sum of squares (<c>RSS</c>)
    /// and observed experimental values (<paramref name="observedValues"/>).
    /// </summary>
    /// <param name="residualSumOfSquares">Residual sum of squares (<c>RSS = ∑(yᵢ - ŷᵢ)²</c>).</param>
    /// <param name="observedValues">Observed experimental values (<c>yᵢ</c>).</param>
    /// <param name="parameterCount">Number of fitted free model parameters (<c>k</c>).</param>
    /// <param name="tolerance">Tolerance for numerical stability.</param>
    /// <returns>Computed <see cref="GoodnessOfFitMetrics"/> containing all goodness-of-fit and information-criterion metrics.</returns>
    GoodnessOfFitMetrics CalculateFromResidualSumOfSquares(double residualSumOfSquares, ReadOnlyMemory<double> observedValues, int parameterCount, double tolerance = MathematicConstants.Tolerance);

    /// <summary>
    /// Computes <c>R²</c>, <c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, <c>BIC</c>, <c>RSS</c>, and <c>TSS</c> from pre-accumulated residual sum of squares (<c>RSS</c>) and total sum of squares (<c>TSS</c>).
    /// </summary>
    /// <param name="residualSumOfSquares">Residual sum of squares (<c>RSS = ∑(yᵢ - ŷᵢ)²</c>).</param>
    /// <param name="totalSumOfSquares">Total sum of squares (<c>TSS = ∑(yᵢ - ȳ)²</c>).</param>
    /// <param name="sampleCount">Total number of observations (<c>n</c>).</param>
    /// <param name="parameterCount">Number of fitted free model parameters (<c>k</c>).</param>
    /// <param name="tolerance">Tolerance for numerical stability.</param>
    /// <returns>Computed <see cref="GoodnessOfFitMetrics"/> containing all goodness-of-fit and information-criterion metrics.</returns>
    GoodnessOfFitMetrics CalculateFromResidualSumOfSquares(double residualSumOfSquares, double totalSumOfSquares, int sampleCount, int parameterCount, double tolerance = MathematicConstants.Tolerance);
}
