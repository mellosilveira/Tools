using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps;

/// <summary>
/// Pure statistical and forward-accuracy assertions for <see cref="MechanicalModelCurveFitOutput"/> and
/// <see cref="CurveFitValidationReport"/> instances in acceptance tests.
/// </summary>
public static class CurveFitStatisticsAssertions
{
    private const double FormulaTolerance = 1e-6;

    /// <summary>
    /// Validates internal mathematical consistency of the statistical metrics and confidence intervals
    /// reported by the curve fitter.
    /// </summary>
    /// <param name="context">Descriptive scenario/output context for diagnostic failure messages.</param>
    /// <param name="output">Curve-fitter output to audit.</param>
    public static void AssertReportedStatisticsAndConfidenceIntervals(string context, MechanicalModelCurveFitOutput output)
    {
        Assert.NotNull(output.ConstitutiveParameters);
        Assert.NotNull(output.GoodnessOfFit);
        Assert.NotEmpty(output.CurveSegments);
        Assert.NotEmpty(output.ConfidenceIntervals);

        GoodnessOfFitMetrics metrics = output.GoodnessOfFit;
        Assert.True(double.IsFinite(metrics.RSquared), $"{context}: Reported RSquared must be finite.");
        Assert.True(
            output.AcceptedRange.InitialPoint >= 0.0 && output.AcceptedRange.FinalPoint >= output.AcceptedRange.InitialPoint,
            $"{context}: AcceptedRange [{output.AcceptedRange.InitialPoint}, {output.AcceptedRange.FinalPoint}] is invalid.");
        Assert.True(double.IsFinite(metrics.AdjustedRSquared), $"{context}: Reported AdjustedRSquared must be finite.");
        Assert.True(double.IsFinite(metrics.RootMeanSquaredError), $"{context}: Reported RMSE must be finite.");
        Assert.True(double.IsFinite(metrics.ResidualSumOfSquares), $"{context}: Reported RSS must be finite.");
        Assert.True(double.IsFinite(metrics.Aic), $"{context}: Reported AIC must be finite.");
        Assert.True(double.IsFinite(metrics.Bic), $"{context}: Reported BIC must be finite.");

        Assert.True(metrics.ResidualSumOfSquares >= 0.0, $"{context}: Reported RSS ({metrics.ResidualSumOfSquares}) cannot be negative.");
        Assert.True(metrics.RootMeanSquaredError >= 0.0, $"{context}: Reported RMSE ({metrics.RootMeanSquaredError}) cannot be negative.");
        Assert.True(metrics.SampleCount > 0, $"{context}: Reported SampleCount must be positive.");
        Assert.True(metrics.ParameterCount > 0, $"{context}: Reported ParameterCount must be positive.");
        Assert.True(
            metrics.ParameterCount <= output.ConfidenceIntervals.Count,
            $"{context}: Reported ParameterCount ({metrics.ParameterCount}) cannot exceed ConfidenceIntervals.Count ({output.ConfidenceIntervals.Count}).");

        double expectedRmse = Math.Sqrt(metrics.ResidualSumOfSquares / metrics.SampleCount);
        double rmseDiff = Math.Abs(metrics.RootMeanSquaredError - expectedRmse);
        Assert.True(
            rmseDiff <= FormulaTolerance,
            $"{context}: Reported RMSE ({metrics.RootMeanSquaredError:G10}) does not match sqrt(RSS / n) ({expectedRmse:G10}).");

        if (metrics.SampleCount > metrics.ParameterCount && metrics.RSquared <= 1.0)
        {
            Assert.True(
                metrics.AdjustedRSquared <= metrics.RSquared + FormulaTolerance,
                $"{context}: Reported AdjustedRSquared ({metrics.AdjustedRSquared:F6}) cannot exceed RSquared ({metrics.RSquared:F6}).");
        }

        if (metrics.SampleCount >= 8)
        {
            Assert.True(
                metrics.Bic > metrics.Aic,
                $"{context}: Reported BIC ({metrics.Bic:F4}) must exceed AIC ({metrics.Aic:F4}) when SampleCount >= 8 (n={metrics.SampleCount}).");
        }

        for (int i = 0; i < output.ConfidenceIntervals.Count; i++)
        {
            MechanicalModelParameterConfidenceInterval ci = output.ConfidenceIntervals[i];
            Assert.False(string.IsNullOrWhiteSpace(ci.ParameterName), $"{context}: ConfidenceInterval[{i}] must have a non-empty ParameterName.");
            Assert.True(double.IsFinite(ci.Value), $"{context}: Parameter '{ci.ParameterName}' Value must be finite.");
            Assert.True(double.IsFinite(ci.LowerBound), $"{context}: Parameter '{ci.ParameterName}' LowerBound must be finite.");
            Assert.True(double.IsFinite(ci.UpperBound), $"{context}: Parameter '{ci.ParameterName}' UpperBound must be finite.");
            bool isStdErrorFinite = double.IsFinite(ci.StandardError);
            Assert.True(isStdErrorFinite && ci.StandardError >= 0.0, $"{context}: Parameter '{ci.ParameterName}' StandardError ({ci.StandardError}) must be finite and non-negative.");
            Assert.True(ci.LowerBound <= ci.UpperBound + FormulaTolerance, $"{context}: Parameter '{ci.ParameterName}' LowerBound ({ci.LowerBound}) exceeds UpperBound ({ci.UpperBound}).");
            Assert.True(
                ci.Value >= ci.LowerBound - FormulaTolerance && ci.Value <= ci.UpperBound + FormulaTolerance,
                $"{context}: Parameter '{ci.ParameterName}' Value ({ci.Value}) lies outside [{ci.LowerBound}, {ci.UpperBound}].");
            Assert.True(ci.ConfidenceLevel > 0.0 && ci.ConfidenceLevel < 1.0, $"{context}: Parameter '{ci.ParameterName}' ConfidenceLevel ({ci.ConfidenceLevel}) must be in (0, 1).");
        }
    }

    /// <summary>
    /// Validates the forward-simulated stress predictions, generated CSV artifact, range-normalized RMSE,
    /// independent forward <c>R²</c>, and agreement between reported and independently recomputed metrics.
    /// </summary>
    /// <param name="context">Descriptive scenario/output context for diagnostic failure messages.</param>
    /// <param name="report">Validation report generated by <see cref="CurveFitForwardValidator"/>.</param>
    /// <param name="minimumRSquared">Minimum acceptable coefficient of determination (<c>R²</c>).</param>
    /// <param name="maxNormalizedRmse">Maximum acceptable range-normalized RMSE (<c>NRMSE</c>).</param>
    /// <param name="maxRSquaredDiscrepancy">Maximum allowed absolute gap between reported <c>R²</c> and independently simulated <c>R²</c>.</param>
    /// <param name="expectPointwiseCsv">Whether a pointwise comparison CSV file is expected to exist on disk.</param>
    public static void AssertForwardSimulationAndParity(
        string context,
        CurveFitValidationReport report,
        double minimumRSquared,
        double maxNormalizedRmse,
        double maxRSquaredDiscrepancy,
        bool expectPointwiseCsv = true)
    {
        if (expectPointwiseCsv)
        {
            bool csvExists = File.Exists(report.PointwiseCsvPath);
            Assert.True(csvExists, $"{context}: Expected pointwise comparison CSV at '{report.PointwiseCsvPath}'.");

            FileInfo csvInfo = new(report.PointwiseCsvPath);
            Assert.True(csvInfo.Length > 0L, $"{context}: Pointwise comparison CSV '{report.PointwiseCsvPath}' cannot be empty.");
        }

        Assert.NotEmpty(report.Points);

        for (int i = 0; i < report.Points.Count; i++)
        {
            CurveFitPointComparison pt = report.Points[i];
            Assert.True(pt.NormalizedTime >= 0.0, $"{context}: Point #{i} NormalizedTime ({pt.NormalizedTime}) must be non-negative.");
            Assert.True(double.IsFinite(pt.CalculatedStress), $"{context}: Point #{i} (t={pt.NormalizedTime:F4}) CalculatedStress must be finite.");
            bool isAbsErrorFinite = double.IsFinite(pt.AbsoluteError);
            Assert.True(isAbsErrorFinite && pt.AbsoluteError >= 0.0, $"{context}: Point #{i} AbsoluteError must be finite and non-negative.");
        }

        Assert.True(
            report.ReportedRSquared >= minimumRSquared,
            $"{context}: Reported RSquared ({report.ReportedRSquared:F4}) must be >= {minimumRSquared:F2}. CSV: '{report.PointwiseCsvPath}'.");

        Assert.True(
            report.SimulatedRSquared >= minimumRSquared,
            $"{context}: Independently forward-simulated RSquared ({report.SimulatedRSquared:F4}) must be >= {minimumRSquared:F2} " +
            $"(Reported={report.ReportedRSquared:F4}, MAE={report.MeanAbsoluteError:F6} MPa, MaxAbs={report.MaxAbsoluteError:F6} MPa, NRMSE={report.NormalizedRootMeanSquaredError:F4}). CSV: '{report.PointwiseCsvPath}'.");

        double rSquaredGap = Math.Abs(report.ReportedRSquared - report.SimulatedRSquared);
        Assert.True(
            rSquaredGap <= maxRSquaredDiscrepancy,
            $"{context}: Reported RSquared ({report.ReportedRSquared:F4}) diverges from forward-simulated RSquared ({report.SimulatedRSquared:F4}) " +
            $"by {rSquaredGap:F4} (max allowed {maxRSquaredDiscrepancy:F4}). CSV: '{report.PointwiseCsvPath}'.");

        Assert.True(
            report.NormalizedRootMeanSquaredError <= maxNormalizedRmse,
            $"{context}: Forward NRMSE ({report.NormalizedRootMeanSquaredError:F4}) exceeds threshold {maxNormalizedRmse:F4} " +
            $"(RMSE={report.SimulatedMetrics.RootMeanSquaredError:F6} MPa, P95Abs={report.P95AbsoluteError:F6} MPa). CSV: '{report.PointwiseCsvPath}'.");
    }
}
