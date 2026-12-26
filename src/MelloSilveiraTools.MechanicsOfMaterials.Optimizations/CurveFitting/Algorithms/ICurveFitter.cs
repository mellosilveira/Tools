using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;

/// <summary>
/// Defines a numerical curve fitting engine capable of optimizing parameters and estimating confidence intervals.
/// </summary>
public interface ICurveFitter
{
    /// <summary>
    /// Fits the model defined in <paramref name="input"/> and returns optimized parameters, goodness-of-fit metrics, and confidence intervals.
    /// </summary>
    /// <param name="input">The curve fitting problem input definition.</param>
    /// <returns>The curve fitting output.</returns>
    CurveFitOutput Fit(CurveFitInput input);

    /// <summary>
    /// Builds parameter confidence intervals from precomputed <c>diag((JᵀJ)⁻¹)</c> values, residual sum of squares, and sample count.
    /// </summary>
    /// <param name="parameters">Fitted parameter vector.</param>
    /// <param name="diagonalInvJtJ">Diagonal entries of the inverse normal matrix <c>(JᵀJ)⁻¹</c>, aligned with <paramref name="parameters"/>.</param>
    /// <param name="residualSumOfSquares">Residual sum of squares (<c>RSS</c>).</param>
    /// <param name="sampleCount">Total number of observations (<c>n</c>).</param>
    /// <param name="confidenceLevel">Desired confidence level (e.g., <c>0.95</c>).</param>
    /// <returns>Array of parameter confidence intervals aligned with <paramref name="parameters"/>.</returns>
    ParameterConfidenceInterval[] BuildConfidenceIntervals(double[] parameters, double[] diagonalInvJtJ, double residualSumOfSquares, int sampleCount, double confidenceLevel);
}
