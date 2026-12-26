using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using System.Runtime.CompilerServices;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Maxwell;

/// <summary>
/// Step for linear Maxwell viscoelastic curve fitting.
/// </summary>
/// <param name="mechanicalModelCalculator">The calculator for Maxwell viscoelastic constitutive calculations.</param>
/// <param name="curveFitter">The optimization engine for non-linear regression.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
/// <param name="coarseTimeStepScales">Optional coarse-to-fine time-step scale multipliers. When <see langword="null"/>, defaults to the step base values.</param>
public class MaxwellCurveFitterStep(
    IMaxwellModelCalculator mechanicalModelCalculator,
    ICurveFitter curveFitter,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    double targetRSquared,
    double confidenceLevel = 0.95,
    IReadOnlyList<double>? coarseTimeStepScales = null)
    : MechanicalModelCurveFitterStepBase(goodnessOfFitCalculator, targetRSquared, confidenceLevel, coarseTimeStepScales), ISingleCycleCurveFitterStep
{
    private const int StiffnessIndex = 0;
    private const int ViscosityIndex = 1;
    private static readonly double[] LowerBounds = [1e-6, 1e-6];
    private static readonly double[] UpperBounds = [1e6, 1e9];

    /// <inheritdoc />
    protected override string MechanicalModelName => nameof(MechanicalModel.Maxwell);

    /// <inheritdoc />
    protected override LoadResponseRelationship LoadResponseRelationship => LoadResponseRelationship.StressStrain;

    /// <inheritdoc />
    protected override ViscoelasticEffect ViscoelasticEffect => ViscoelasticEffect.Relaxation;

    /// <inheritdoc />
    public async IAsyncEnumerable<MechanicalModelCurveFitOutput> ExecuteAsync(CurveCycle cycle, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        CurveSegment combinedSegment = cycle.Combined;
        double rampTime = cycle.RampTime;
        double[] initialParameters = EstimateInitialParameters(cycle);

        yield return Fit(cycle.Segments, combinedSegment, rampTime, initialParameters, RampTimeConsideration.ConsiderWithoutViscoelasticEffect);
        yield return Fit(cycle.Segments, combinedSegment, rampTime, initialParameters, RampTimeConsideration.ConsiderWithViscoelasticEffect);

        await Task.CompletedTask;
    }

    private MechanicalModelCurveFitOutput Fit(CurveSegment[] segments, CurveSegment combinedSegment, double rampTime, double[] initialParameters, RampTimeConsideration rampTimeConsideration)
    {
        MechanicalModelInput<MaxwellConstitutiveParameters> baseInput = CreateModelInput<MaxwellConstitutiveParameters>(combinedSegment, rampTimeConsideration, rampTime);

        CurveFitInput fitInput = new()
        {
            IndependentVariables = [combinedSegment.TimePoints],
            DependentVariable = combinedSegment.ExperimentalStress,
            Calculate = CreateModelEvaluator(
                baseInput,
                static parameters => new MaxwellConstitutiveParameters { Stiffness = parameters[StiffnessIndex], Viscosity = parameters[ViscosityIndex] },
                mechanicalModelCalculator.CalculateStress),
            LowerBounds = LowerBounds,
            UpperBounds = UpperBounds,
            InitialParameters = initialParameters,
            Profile = CurveFitProfile.Standard,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        CurveFitOutput fitOutput = curveFitter.Fit(fitInput);
        MaxwellConstitutiveParameters constitutiveParameters = new() { Stiffness = fitOutput.OptimizedParameters[StiffnessIndex], Viscosity = fitOutput.OptimizedParameters[ViscosityIndex] };
        return CreateCurveFitOutput(
            segments,
            [
                new(nameof(MaxwellConstitutiveParameters.Stiffness), fitOutput.ConfidenceIntervals[StiffnessIndex]),
                new(nameof(MaxwellConstitutiveParameters.Viscosity), fitOutput.ConfidenceIntervals[ViscosityIndex])
            ],
            constitutiveParameters,
            fitOutput,
            baseInput.AcceptedStrainRange,
            baseInput.RampTimeConsideration);
    }

    private static double[] EstimateInitialParameters(CurveCycle cycle)
    {
        CurveSegment relaxation = cycle.Relaxation;

        ReadOnlySpan<double> relaxTimes = relaxation.TimePoints.Span;
        ReadOnlySpan<double> relaxStress = relaxation.ExperimentalStress.Span;
        double initialStrain = relaxation.ExperimentalStrain.Span[0];
        double initialStress = relaxStress[0];
        double finalStress = relaxStress[^1];

        double duration = relaxTimes[^1] - relaxTimes[0];
        double initialTau = initialStress > finalStress && finalStress > 0.0
            ? Math.Clamp(duration / Math.Log(initialStress / finalStress), 1e-2, 1e5)
            : 10.0;

        double rawStiffness = Math.Abs(initialStrain) > 1e-12 ? initialStress / initialStrain : 1.0;
        double initialStiffness = double.IsFinite(rawStiffness) ? Math.Clamp(rawStiffness, 1e-3, 1e5) : 1.0;
        double initialViscosity = Math.Clamp(initialStiffness * initialTau, 1e-3, 1e8);
        return [initialStiffness, initialViscosity];
    }
}
