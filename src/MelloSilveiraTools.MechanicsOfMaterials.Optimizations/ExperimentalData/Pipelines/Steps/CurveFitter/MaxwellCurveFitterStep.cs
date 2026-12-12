using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Implements <see cref="IMechanicalModelCurveFitterStep"/> for the linear Maxwell viscoelastic model.
/// Uses <see cref="RampTimeConsideration.Disregard"/> for ramp-only (<c>[Ramp]</c>) and ramp-free segments (e.g. <c>[Relaxation]</c>),
/// and <see cref="RampTimeConsideration.ConsiderWithViscoelasticEffect"/> when combining <see cref="SegmentType.Ramp"/> with subsequent phases,
/// always evaluating the global constitutive stress equation.
/// </summary>
/// <param name="mechanicalModelCalculator">The calculator for Maxwell viscoelastic constitutive calculations.</param>
/// <param name="curveFitter">The optimization engine for non-linear regression.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetSegments">Target segment types configured for fitting.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
public sealed class MaxwellCurveFitterStep(
    IMaxwellModelCalculator mechanicalModelCalculator,
    ICurveFitter curveFitter,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    IReadOnlyList<SegmentType> targetSegments,
    double targetRSquared,
    double confidenceLevel = 0.95)
    : MechanicalModelCurveFitterStepBase(goodnessOfFitCalculator, targetSegments, targetRSquared, confidenceLevel)
{
    private static readonly double[] LowerBounds = [1e-6, 1e-6];
    private static readonly double[] UpperBounds = [1e6, 1e9];

    /// <inheritdoc />
    protected override string MechanicalModelName => nameof(MechanicalModel.Maxwell);

    /// <inheritdoc />
    protected override LoadResponseRelationship LoadResponseRelationship => LoadResponseRelationship.StressStrain;

    /// <inheritdoc />
    protected override ViscoelasticEffect ViscoelasticEffect => ViscoelasticEffect.Relaxation;

    /// <inheritdoc />
    protected override IEnumerable<MechanicalModelCurveFitOutput> FitCycle(CurveSegment[] cycle)
    {
        bool hasRamp = cycle.Any(static s => s.Type is SegmentType.Ramp);
        bool isRampOnly = cycle.Length == 1 && hasRamp;
        RampTimeConsideration consideration = isRampOnly || !hasRamp
            ? RampTimeConsideration.Disregard
            : RampTimeConsideration.ConsiderWithViscoelasticEffect;

        (CurveSegment combinedSegment, double? rampTime) = CombineSegments(cycle);
        double? effectiveRampTime = consideration is RampTimeConsideration.Disregard ? null : rampTime;
        double[] initialParameters = EstimateInitialParameters(cycle, combinedSegment);

        MechanicalModelInput<MaxwellConstitutiveParameters> baseInput = CreateModelInput<MaxwellConstitutiveParameters>(
            combinedSegment,
            consideration,
            effectiveRampTime);

        CurveFitInput fitInput = new()
        {
            IndependentVariables = [combinedSegment.TimePoints],
            DependentVariable = combinedSegment.ExperimentalStress,
            Calculate = (parameters, xValues) =>
            {
                MaxwellConstitutiveParameters candidateParameters = new() { Stiffness = parameters[0], Viscosity = parameters[1] };
                MechanicalModelInput<MaxwellConstitutiveParameters> currentInput = baseInput with { ConstitutiveParameters = candidateParameters };
                return mechanicalModelCalculator.CalculateStress(currentInput, xValues[0]);
            },
            LowerBounds = LowerBounds,
            UpperBounds = UpperBounds,
            InitialParameters = initialParameters,
            Profile = CurveFitProfile.Standard,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        CurveFitOutput fitOutput = curveFitter.Fit(fitInput);
        MaxwellConstitutiveParameters constitutiveParameters = new()
        {
            Stiffness = fitOutput.ConfidenceIntervals[0].Value,
            Viscosity = fitOutput.ConfidenceIntervals[1].Value
        };

        AcceptedRange acceptedStrainRange = new(combinedSegment.ExperimentalStrain.Min(), combinedSegment.ExperimentalStrain.Max());
        List<MechanicalModelParameterConfidenceInterval> confidenceIntervals =
        [
            new(fitOutput.ConfidenceIntervals[0], nameof(MaxwellConstitutiveParameters.Stiffness)),
            new(fitOutput.ConfidenceIntervals[1], nameof(MaxwellConstitutiveParameters.Viscosity))
        ];

        yield return CreateCurveFitOutput(
            cycle,
            constitutiveParameters,
            acceptedStrainRange,
            consideration,
            fitOutput.RSquared,
            fitOutput.ResidualSumOfSquares,
            fitOutput.Iterations,
            confidenceIntervals,
            sampleCountOverride: combinedSegment.TimePoints.Length);
    }

    private static double[] EstimateInitialParameters(CurveSegment[] cycle, CurveSegment combinedSegment)
    {
        CurveSegment? relaxation = cycle.FirstOrDefault(static s => s.Type is SegmentType.Relaxation);
        if (relaxation is not null)
        {
            double initialStrain = Math.Max(relaxation.ExperimentalStrain[0], 1e-9);
            double initialStress = relaxation.ExperimentalStress[0];
            double initialStiffness = Math.Clamp(initialStress / initialStrain, 1e-3, 1e5);

            double duration = relaxation.TimePoints[^1] - relaxation.TimePoints[0];
            double finalStress = relaxation.ExperimentalStress[^1];
            double initialTau = duration > 0.0 && initialStress > finalStress && finalStress > 0.0
                ? Math.Clamp(duration / Math.Log(initialStress / finalStress), 1e-2, 1e5)
                : 10.0;

            double initialViscosity = Math.Clamp(initialStiffness * initialTau, 1e-3, 1e8);
            return [initialStiffness, initialViscosity];
        }

        double rampModulus = EstimateInitialTangentModulus(combinedSegment);
        double totalDuration = combinedSegment.TimePoints.Length > 1 ? Math.Max(combinedSegment.TimePoints[^1] - combinedSegment.TimePoints[0], 1.0) : 1.0;
        double rampViscosity = Math.Clamp(rampModulus * totalDuration * 5.0, 1e-3, 1e8);
        return [rampModulus, rampViscosity];
    }
}
