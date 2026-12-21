namespace MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;

/// <summary>
/// Holds goodness-of-fit and information-criterion model evaluation metrics
/// (<c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, <c>BIC</c>, <c>RSS</c>).
/// </summary>
/// <param name="AdjustedRSquared">The adjusted coefficient of determination (<c>R²_adj = 1 - (1 - R²) · (n - 1) / (n - k)</c>).</param>
/// <param name="RootMeanSquaredError">The root mean squared error (<c>RMSE = √(RSS / n)</c>).</param>
/// <param name="Aic">Akaike Information Criterion (<c>AIC = n · ln(max(RSS / n, ε)) + 2k</c>).</param>
/// <param name="Bic">Bayesian Information Criterion (<c>BIC = n · ln(max(RSS / n, ε)) + k · ln(n)</c>).</param>
/// <param name="ResidualSumOfSquares">The residual sum of squares (<c>RSS = ∑(yᵢ - ŷᵢ)²</c>).</param>
/// <param name="SampleCount">Total number of paired observations (<c>n</c>).</param>
/// <param name="ParameterCount">Number of fitted model parameters (<c>k</c>).</param>
public sealed record GoodnessOfFitMetrics(
    double AdjustedRSquared,
    double RootMeanSquaredError,
    double Aic,
    double Bic,
    double ResidualSumOfSquares,
    int SampleCount,
    int ParameterCount);
