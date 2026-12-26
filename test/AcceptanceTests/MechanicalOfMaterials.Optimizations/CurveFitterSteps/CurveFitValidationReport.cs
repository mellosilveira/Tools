using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;

namespace AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps;

/// <summary>
/// Represents a single experimental-versus-calculated stress comparison point produced by forward evaluation
/// of fitted <c>ConstitutiveParameters</c>.
/// </summary>
/// <param name="CycleIndex">Zero-based cycle index within the validated output.</param>
/// <param name="SegmentType">Physical loading phase of the experimental sample.</param>
/// <param name="RawTime">Original experimental timestamp (s).</param>
/// <param name="NormalizedTime">Zero-based cycle timestamp (s), always non-negative.</param>
/// <param name="ExperimentalStrain">Experimental strain (dimensionless).</param>
/// <param name="ExperimentalStress">Observed experimental stress (MPa).</param>
/// <param name="CalculatedStress">Forward-calculated stress from the fitted constitutive parameters (MPa).</param>
/// <param name="SignedError">Signed stress residual (<c>CalculatedStress - ExperimentalStress</c>, MPa).</param>
/// <param name="AbsoluteError">Absolute stress error (<c>|CalculatedStress - ExperimentalStress|</c>, MPa).</param>
/// <param name="PercentageError">Pointwise percentage error relative to <c>|ExperimentalStress|</c>, or <see langword="null"/> when <c>|ExperimentalStress| &lt;= Tolerance</c>.</param>
/// <param name="PeakNormalizedPercentageError">Percentage error normalized by the cycle peak stress (<c>100 * AbsoluteError / PeakStress</c>).</param>
public readonly record struct CurveFitPointComparison(
    int CycleIndex,
    SegmentType SegmentType,
    double RawTime,
    double NormalizedTime,
    double ExperimentalStrain,
    double ExperimentalStress,
    double CalculatedStress,
    double SignedError,
    double AbsoluteError,
    double? PercentageError,
    double PeakNormalizedPercentageError);

/// <summary>
/// Aggregated residual diagnostics restricted to a single physical <see cref="SegmentType"/> phase.
/// </summary>
/// <param name="SegmentType">Physical loading phase.</param>
/// <param name="SampleCount">Number of experimental points in this phase.</param>
/// <param name="MeanAbsoluteError">Mean absolute stress error (MPa).</param>
/// <param name="MaxAbsoluteError">Maximum absolute stress error (<c>L∞</c>, MPa).</param>
/// <param name="P95AbsoluteError">95th-percentile absolute stress error (MPa).</param>
/// <param name="MeanSignedError">Mean signed residual indicating systematic bias (MPa).</param>
/// <param name="MeanAbsolutePercentageError">Mean absolute percentage error (%) across non-zero experimental stress points, or <see langword="null"/> if none qualify.</param>
public readonly record struct PhaseErrorSummary(
    SegmentType SegmentType,
    int SampleCount,
    double MeanAbsoluteError,
    double MaxAbsoluteError,
    double P95AbsoluteError,
    double MeanSignedError,
    double? MeanAbsolutePercentageError);

/// <summary>
/// Full forward-validation report comparing reported curve-fitter statistics against independently recomputed
/// stress predictions and statistical metrics.
/// </summary>
/// <param name="MechanicalModelName">Constitutive model identifier.</param>
/// <param name="ScenarioName">Human-readable segment scenario identifier.</param>
/// <param name="OutputIndex">Zero-based index of the validated output within the scenario.</param>
/// <param name="RampTimeConsideration">Ramp-time consideration associated with the fitted output.</param>
/// <param name="ReportedRSquared">Coefficient of determination reported by the curve fitter.</param>
/// <param name="SimulatedRSquared">Coefficient of determination independently recomputed from forward stress evaluation.</param>
/// <param name="ReportedMetrics">Goodness-of-fit metrics reported by the curve fitter.</param>
/// <param name="SimulatedMetrics">Goodness-of-fit metrics independently recomputed from forward stress evaluation.</param>
/// <param name="MeanAbsoluteError">Overall mean absolute stress error (MPa).</param>
/// <param name="MaxAbsoluteError">Overall maximum absolute stress error (<c>L∞</c>, MPa).</param>
/// <param name="P95AbsoluteError">Overall 95th-percentile absolute stress error (MPa).</param>
/// <param name="NormalizedRootMeanSquaredError">Range-normalized RMSE (<c>RMSE / (max(σ_exp) - min(σ_exp))</c>).</param>
/// <param name="MeanSignedError">Mean signed residual across all points (MPa).</param>
/// <param name="MeanAbsolutePercentageError">Mean absolute percentage error (%) across points with <c>|σ_exp| &gt; Tolerance</c>.</param>
/// <param name="PeakStressErrorPercent">Percentage error at the peak experimental stress point (%).</param>
/// <param name="FinalStressErrorPercent">Percentage error at the final experimental point (%).</param>
/// <param name="PhaseSummaries">Error diagnostics stratified by <see cref="SegmentType"/>.</param>
/// <param name="Points">Full pointwise experimental-vs-calculated comparison table.</param>
/// <param name="PointwiseCsvPath">Absolute path of the generated pointwise CSV report.</param>
public sealed record CurveFitValidationReport(
    string MechanicalModelName,
    string ScenarioName,
    int OutputIndex,
    RampTimeConsideration RampTimeConsideration,
    double ReportedRSquared,
    double SimulatedRSquared,
    GoodnessOfFitMetrics ReportedMetrics,
    GoodnessOfFitMetrics SimulatedMetrics,
    double MeanAbsoluteError,
    double MaxAbsoluteError,
    double P95AbsoluteError,
    double NormalizedRootMeanSquaredError,
    double MeanSignedError,
    double? MeanAbsolutePercentageError,
    double PeakStressErrorPercent,
    double FinalStressErrorPercent,
    IReadOnlyList<PhaseErrorSummary> PhaseSummaries,
    IReadOnlyList<CurveFitPointComparison> Points,
    string PointwiseCsvPath);
