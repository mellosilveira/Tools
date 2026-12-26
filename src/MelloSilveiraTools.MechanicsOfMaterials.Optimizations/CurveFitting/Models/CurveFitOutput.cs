using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;

/// <summary>
/// Output data structure resulting from numerical curve fitting optimization.
/// Unifies optimized parameter values, their statistical confidence intervals, and goodness-of-fit metrics.
/// </summary>
/// <param name="ConfidenceIntervals">The list of optimized parameters with their point estimates and confidence intervals.</param>
/// <param name="GoodnessOfFit">Goodness-of-fit and information-criterion evaluation metrics (<c>R²</c>, <c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, <c>BIC</c>, <c>RSS</c>, <c>TSS</c>, sample count, and parameter count).</param>
/// <param name="Iterations">The total number of iterations executed by the optimizer.</param>
public record CurveFitOutput(
    IReadOnlyList<ParameterConfidenceInterval> ConfidenceIntervals,
    GoodnessOfFitMetrics GoodnessOfFit,
    int Iterations)
{
    /// <summary>
    /// Gets the raw array of optimized parameter point estimates extracted from <see cref="ConfidenceIntervals"/>.
    /// </summary>
    public double[] OptimizedParameters => field ??= [.. ConfidenceIntervals.Select(interval => interval.Value)];
}
