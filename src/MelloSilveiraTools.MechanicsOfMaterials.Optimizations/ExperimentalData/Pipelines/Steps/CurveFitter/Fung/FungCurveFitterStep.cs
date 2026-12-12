using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.Fung;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExtensionMethods;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Fung;

/// <summary>
/// Implements <see cref="IMechanicalModelCurveFitterStep"/> for the classic Fung quasi-linear viscoelastic (QLV) model
/// across <c>[Ramp, Relaxation]</c>, <c>[Ramp, Relaxation, Descent]</c>, and <c>[Ramp, Relaxation, Descent, Recovery]</c>.
/// </summary>
/// <param name="mechanicalModelCalculator">The calculator for Fung viscoelastic constitutive calculations.</param>
/// <param name="curveFitter">The optimization engine for non-linear regression.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetSegments">Target segment types configured for fitting.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
public sealed class FungCurveFitterStep(
    IFungModelCalculator mechanicalModelCalculator,
    ICurveFitter curveFitter,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    IReadOnlyList<SegmentType> targetSegments,
    double targetRSquared,
    double confidenceLevel = 0.95)
    : QuasiLinearCurveFitterStepBase<FungConstitutiveParameters, ReducedRelaxationFunction>(
        mechanicalModelCalculator,
        curveFitter,
        goodnessOfFitCalculator,
        targetSegments,
        targetRSquared,
        confidenceLevel)
{
    private static readonly ReducedRelaxationFunction NeutralFunction = new(0.0, 1.0, 100.0);

    /// <inheritdoc />
    protected override string MechanicalModelName => nameof(MechanicalModel.Fung);

    /// <inheritdoc />
    protected override ReducedRelaxationFunction NeutralReducedRelaxationFunction => NeutralFunction;

    /// <inheritdoc />
    protected override double[] GetRelaxationLowerBounds() => FungLogarithmicEstimator.RelaxationLowerBounds;

    /// <inheritdoc />
    protected override double[] GetRelaxationUpperBounds() => FungLogarithmicEstimator.RelaxationUpperBounds;

    /// <inheritdoc />
    protected override double[] EstimateInitialRelaxationParameters(CurveSegment relaxation)
    {
        double[] relaxationTime = relaxation.TimePoints.TranslateToOrigin();
        double[] normalizedStress = relaxation.ExperimentalStress.Normalize(relaxation.ExperimentalStress[0]);

        FungLogarithmicEstimationResult logEstimation = FungLogarithmicEstimator.Estimate(relaxationTime, normalizedStress);
        return logEstimation.RSquared >= FungLogarithmicEstimator.MinimumLogarithmicRSquared
            ? [logEstimation.InitialC, logEstimation.FastRelaxationTime, logEstimation.SlowRelaxationTime]
            : FungLogarithmicEstimator.DefaultInitialParameters;
    }

    /// <inheritdoc />
    protected override ReducedRelaxationFunction CreateReducedRelaxationFunction(IReadOnlyList<double> relaxationValues)
        => new(relaxationValues[0], relaxationValues[1], relaxationValues[2]);

    /// <inheritdoc />
    protected override FungConstitutiveParameters CreateConstitutiveParameters(
        double elasticStressConstant,
        double elasticPowerConstant,
        ReducedRelaxationFunction reducedRelaxationFunction)
        => new(elasticStressConstant, elasticPowerConstant, reducedRelaxationFunction);

    /// <inheritdoc />
    protected override IReadOnlyList<MechanicalModelParameterConfidenceInterval> BuildRelaxationConfidenceIntervals(
        IReadOnlyList<ParameterConfidenceInterval> rawConfidenceIntervals,
        int startIndex) =>
        [
            new(rawConfidenceIntervals[startIndex], nameof(ReducedRelaxationFunction.RelaxationStiffness)),
            new(rawConfidenceIntervals[startIndex + 1], nameof(ReducedRelaxationFunction.FastRelaxationTime)),
            new(rawConfidenceIntervals[startIndex + 2], nameof(ReducedRelaxationFunction.SlowRelaxationTime))
        ];
}
