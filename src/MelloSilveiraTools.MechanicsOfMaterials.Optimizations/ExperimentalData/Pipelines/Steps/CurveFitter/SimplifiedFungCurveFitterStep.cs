using MelloSilveiraTools.Mathematics.Expressions;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.SimplifiedFung;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Implements <see cref="IMechanicalModelCurveFitterStep"/> for the Simplified Fung quasi-linear viscoelastic (QLV) model
/// across <c>[Ramp, Relaxation]</c>, <c>[Ramp, Relaxation, Descent]</c>, and <c>[Ramp, Relaxation, Descent, Recovery]</c>.
/// Parameterizes the normalized Prony series with <c>c₀ = 1 - (A₁ + A₂ + A₃)</c> so <c>G(0) = 1</c> identically.
/// </summary>
/// <param name="mechanicalModelCalculator">The calculator for Simplified Fung viscoelastic constitutive calculations.</param>
/// <param name="curveFitter">The optimization engine for non-linear regression.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetSegments">Target segment types configured for fitting.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
public sealed class SimplifiedFungCurveFitterStep(
    ISimplifiedFungModelCalculator mechanicalModelCalculator,
    ICurveFitter curveFitter,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    IReadOnlyList<SegmentType> targetSegments,
    double targetRSquared,
    double confidenceLevel = 0.95)
    : QuasiLinearCurveFitterStepBase<SimplifiedFungConstitutiveParameters, PronySeries>(
        mechanicalModelCalculator,
        curveFitter,
        goodnessOfFitCalculator,
        targetSegments,
        targetRSquared,
        confidenceLevel)
{
    private static readonly double[] RelaxationLowerBounds = [0.0, -1.0, 0.0, -10.0, 0.0, -100.0];
    private static readonly double[] RelaxationUpperBounds = [1.0, -1e-6, 1.0, -1e-5, 1.0, -1e-4];
    private static readonly double[] RelaxationInitialParameters = [0.2, -0.002, 0.15, -0.04, 0.15, -0.8];
    private static readonly PronySeries NeutralFunction = new(1.0, [0.0, -0.002, 0.0, -0.04, 0.0, -0.8]);

    /// <inheritdoc />
    protected override string MechanicalModelName => nameof(MechanicalModel.SimplifiedFung);

    /// <inheritdoc />
    protected override PronySeries NeutralReducedRelaxationFunction => NeutralFunction;

    /// <inheritdoc />
    protected override Func<double[], bool>? ValidateRelaxationParameters
        => parameters => (parameters[0] + parameters[2] + parameters[4]) <= 1.0 && parameters[1] > parameters[3] && parameters[3] > parameters[5];

    /// <inheritdoc />
    protected override double[] GetRelaxationLowerBounds() => RelaxationLowerBounds;

    /// <inheritdoc />
    protected override double[] GetRelaxationUpperBounds() => RelaxationUpperBounds;

    /// <inheritdoc />
    protected override double[] EstimateInitialRelaxationParameters(CurveSegment relaxation) => RelaxationInitialParameters;

    /// <inheritdoc />
    protected override PronySeries CreateReducedRelaxationFunction(IReadOnlyList<double> relaxationValues)
    {
        double independentParameter = Math.Max(0.0, 1.0 - (relaxationValues[0] + relaxationValues[2] + relaxationValues[4]));
        return new PronySeries(
            independentParameter,
            [
                relaxationValues[0],
                relaxationValues[1],
                relaxationValues[2],
                relaxationValues[3],
                relaxationValues[4],
                relaxationValues[5]
            ]);
    }

    /// <inheritdoc />
    protected override SimplifiedFungConstitutiveParameters CreateConstitutiveParameters(
        double elasticStressConstant,
        double elasticPowerConstant,
        PronySeries reducedRelaxationFunction)
        => new(elasticStressConstant, elasticPowerConstant, reducedRelaxationFunction);

    /// <inheritdoc />
    protected override IReadOnlyList<MechanicalModelParameterConfidenceInterval> BuildRelaxationConfidenceIntervals(
        IReadOnlyList<ParameterConfidenceInterval> rawConfidenceIntervals,
        int startIndex)
    {
        ParameterConfidenceInterval a1 = rawConfidenceIntervals[startIndex];
        ParameterConfidenceInterval b1 = rawConfidenceIntervals[startIndex + 1];
        ParameterConfidenceInterval a2 = rawConfidenceIntervals[startIndex + 2];
        ParameterConfidenceInterval b2 = rawConfidenceIntervals[startIndex + 3];
        ParameterConfidenceInterval a3 = rawConfidenceIntervals[startIndex + 4];
        ParameterConfidenceInterval b3 = rawConfidenceIntervals[startIndex + 5];

        double independentValue = Math.Max(0.0, 1.0 - (a1.Value + a2.Value + a3.Value));
        double independentStdError = Math.Sqrt(
            (a1.StandardError * a1.StandardError) +
            (a2.StandardError * a2.StandardError) +
            (a3.StandardError * a3.StandardError));
        double independentLower = Math.Max(0.0, 1.0 - (a1.UpperBound + a2.UpperBound + a3.UpperBound));
        double independentUpper = Math.Min(1.0, 1.0 - (a1.LowerBound + a2.LowerBound + a3.LowerBound));

        ParameterConfidenceInterval independentCi = new(0, independentValue, independentLower, independentUpper, independentStdError, ConfidenceLevel);

        return
        [
            new(independentCi, nameof(PronySeries.IndependentParameter)),
            new(a1, $"{nameof(PronySeries.IteratorCoefficients)}_0"),
            new(b1, $"{nameof(PronySeries.IteratorCoefficients)}_1"),
            new(a2, $"{nameof(PronySeries.IteratorCoefficients)}_2"),
            new(b2, $"{nameof(PronySeries.IteratorCoefficients)}_3"),
            new(a3, $"{nameof(PronySeries.IteratorCoefficients)}_4"),
            new(b3, $"{nameof(PronySeries.IteratorCoefficients)}_5")
        ];
    }
}
