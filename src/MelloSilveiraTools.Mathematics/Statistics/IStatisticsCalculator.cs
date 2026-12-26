namespace MelloSilveiraTools.Mathematics.Statistics;

/// <summary>
/// Service contract for evaluating statistical distribution, central tendencies, and anomalous readings across datasets.
/// Enables business intelligence and quality teams to assess process stability, identify trends,
/// and isolate extreme outliers that could distort reporting and decision-making.
/// </summary>
public interface IStatisticsCalculator
{
    /// <summary>
    /// Computes summary metrics (mean, median, mode, spread) and isolates statistical outliers from the dataset.
    /// </summary>
    /// <param name="values">Collection of numerical observations or sample data points.</param>
    /// <param name="threshold">Sensitivity threshold multiplier for identifying extreme atypical readings.</param>
    /// <returns>A comprehensive summary containing central metrics, dispersion boundaries, and identified outliers.</returns>
    StatisticalData Calculate(ReadOnlyMemory<double> values, double threshold = 3.5);

    /// <summary>
    /// Computes the total sum of squares (<c>TSS = ∑ (yᵢ - ȳ)²</c>) of the provided values.
    /// </summary>
    /// <param name="values">Collection of numerical observations.</param>
    /// <returns>The total sum of squares of <paramref name="values"/>.</returns>
    double CalculateTotalSumOfSquares(ReadOnlyMemory<double> values);

    /// <summary>
    /// Computes the mean (<c>ȳ = (∑ yᵢ) / n</c>) of the provided values.
    /// </summary>
    /// <param name="values">Collection of numerical observations.</param>
    /// <returns>The mean of <paramref name="values"/>.</returns>
    double CalculateMean(ReadOnlyMemory<double> values);
}