using MelloSilveiraTools.Mathematics.Extensions;

namespace MelloSilveiraTools.Mathematics.Statistics;

/// <summary>
/// High-performance statistical analysis engine that computes core indicators and isolates outliers.
/// Delivers robust summary indicators while protecting source datasets against unintended mutations.
/// </summary>
public class StatisticsCalculator : IStatisticsCalculator
{
    private const double ZScoreModifiedConstant = 0.6745;

    /// <inheritdoc/>
    public StatisticalData Calculate(ReadOnlyMemory<double> values, double threshold = 3.5)
    {
        // Copy before sorting so the caller's buffer is never mutated.
        double[] sorted = values.ToArray();
        Array.Sort(sorted);

        (double[] valuesWithoutOutliers, double[] outliers, double lowerLimit, double upperLimit) = CalculateOutliers(sorted, threshold);
        double mean = CalculateMean(valuesWithoutOutliers);
        return new StatisticalData
        (
            Median: CalculateMedian(valuesWithoutOutliers),
            Mode: CalculateMode(valuesWithoutOutliers),
            StandardDeviation: CalculateStandardDeviation(valuesWithoutOutliers, mean),
            Mean: mean,
            Minimum: valuesWithoutOutliers[0],
            Maximum: valuesWithoutOutliers[^1],
            LowerLimit: lowerLimit,
            UpperLimit: upperLimit,
            Outliers: outliers,
            Values: values.ToArray()
        );
    }

    /// <inheritdoc/>
    public double CalculateTotalSumOfSquares(ReadOnlyMemory<double> values) => CalculateTotalSumOfSquares(values.Span, CalculateMean(values));

    /// <inheritdoc/>
    public double CalculateMean(ReadOnlyMemory<double> values)
    {
        ReadOnlySpan<double> span = values.Span;
        double sum = 0.0;
        for (int i = 0; i < span.Length; i++)
            sum += span[i];

        return sum / span.Length;
    }

    private static double CalculateTotalSumOfSquares(ReadOnlySpan<double> values, double mean)
    {
        double totalSumOfSquares = 0.0;
        for (int i = 0; i < values.Length; i++)
            totalSumOfSquares += (values[i] - mean).Squared();

        return totalSumOfSquares;
    }

    private static double CalculateStandardDeviation(double[] values, double mean) => Math.Sqrt(CalculateTotalSumOfSquares(values, mean) / values.Length);

    private static double CalculateMode(double[] sortedValues)
    {
        double mode = sortedValues[0];
        int maxCount = 1;
        double currentVal = sortedValues[0];
        int currentCount = 1;

        for (int i = 1; i < sortedValues.Length; i++)
        {
            if (sortedValues[i] == currentVal)
            {
                currentCount++;
            }
            else
            {
                if (currentCount > maxCount)
                {
                    maxCount = currentCount;
                    mode = currentVal;
                }

                currentVal = sortedValues[i];
                currentCount = 1;
            }
        }

        if (currentCount > maxCount)
        {
            maxCount = currentCount;
            mode = currentVal;
        }

        return maxCount > 1 || sortedValues.Length == 1 ? mode : double.NaN;
    }

    private static double CalculateMedian(double[] sortedValues)
    {
        int midIndex = sortedValues.Length / 2;
        return sortedValues.Length % 2 == 0
            ? (sortedValues[midIndex - 1] + sortedValues[midIndex]) / 2.0
            : sortedValues[midIndex];
    }

    private static (double[] ValuesWithoutOutliers, double[] Outliers, double LowerLimit, double UpperLimit) CalculateOutliers(double[] sortedValues, double threshold)
    {
        if (sortedValues.Length == 0)
        {
            return ([], [], double.NaN, double.NaN);
        }

        double median = CalculateMedian(sortedValues);

        // Compute absolute deviations without LINQ.
        double[] absoluteDeviations = new double[sortedValues.Length];
        for (int i = 0; i < sortedValues.Length; i++)
        {
            absoluteDeviations[i] = Math.Abs(sortedValues[i] - median);
        }

        Array.Sort(absoluteDeviations);

        double mad = CalculateMedian(absoluteDeviations);
        double lowerLimit = median - (threshold * mad) / ZScoreModifiedConstant;
        double upperLimit = median + (threshold * mad) / ZScoreModifiedConstant;

        // Pre-allocate arrays at max capacity, then slice to actual count.
        double[] withoutOutliers = new double[sortedValues.Length];
        double[] outliersArr = new double[sortedValues.Length];
        int withoutCount = 0, outliersCount = 0;

        foreach (double value in sortedValues)
        {
            if (value >= lowerLimit && value <= upperLimit)
            {
                withoutOutliers[withoutCount++] = value;
            }
            else
            {
                outliersArr[outliersCount++] = value;
            }
        }

        return (
            withoutOutliers[..withoutCount],
            outliersArr[..outliersCount],
            lowerLimit,
            upperLimit);
    }
}
