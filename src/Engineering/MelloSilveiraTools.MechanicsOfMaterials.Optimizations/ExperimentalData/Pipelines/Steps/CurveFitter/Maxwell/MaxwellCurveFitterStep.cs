using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExtensionMethods;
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
public class MaxwellCurveFitterStep(
    IMaxwellModelCalculator mechanicalModelCalculator,
    ICurveFitter curveFitter,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    double targetRSquared,
    double confidenceLevel = 0.95)
    : MechanicalModelCurveFitterStepBase(goodnessOfFitCalculator, targetRSquared, confidenceLevel)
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
    public override async IAsyncEnumerable<MechanicalModelCurveFitOutput> ExecuteAsync(CurveSegment[] segments, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        CurveSegment combinedSegment = segments.Combine();
        double rampTime = segments.GetFirstRampTime();
        double[] initialParameters = EstimateInitialParameters(segments);

        yield return Fit(segments, combinedSegment, rampTime, initialParameters, RampTimeConsideration.ConsiderWithoutViscoelasticEffect, cancellationToken);
        yield return Fit(segments, combinedSegment, rampTime, initialParameters, RampTimeConsideration.ConsiderWithViscoelasticEffect, cancellationToken);

        await Task.CompletedTask;
    }

    private MechanicalModelCurveFitOutput Fit(CurveSegment[] segments, CurveSegment combinedSegment, double rampTime, double[] initialParameters, RampTimeConsideration rampTimeConsideration, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        MechanicalModelInput<MaxwellConstitutiveParameters> baseInput = CreateModelInput<MaxwellConstitutiveParameters>(combinedSegment, rampTimeConsideration, rampTime);
        MechanicalModelInput<MaxwellConstitutiveParameters>? cachedInput = null;

        CurveFitInput fitInput = new()
        {
            IndependentVariables = [combinedSegment.TimePoints],
            DependentVariable = combinedSegment.ExperimentalStress,
            Calculate = (parameters, xValues) =>
            {
                if (cachedInput is null || cachedInput.ConstitutiveParameters.Stiffness != parameters[0] || cachedInput.ConstitutiveParameters.Viscosity != parameters[1])
                    cachedInput = baseInput with { ConstitutiveParameters = new MaxwellConstitutiveParameters { Stiffness = parameters[0], Viscosity = parameters[1] } };

                return mechanicalModelCalculator.CalculateStress(cachedInput, xValues[0]);
            },
            LowerBounds = LowerBounds,
            UpperBounds = UpperBounds,
            InitialParameters = initialParameters,
            Profile = CurveFitProfile.Standard,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        CurveFitOutput fitOutput = curveFitter.Fit(fitInput);
        ParameterConfidenceInterval stiffnessCi = fitOutput.ConfidenceIntervals[0];
        ParameterConfidenceInterval viscosityCi = fitOutput.ConfidenceIntervals[1];

        MaxwellConstitutiveParameters constitutiveParameters = new() { Stiffness = stiffnessCi.Value, Viscosity = viscosityCi.Value };
        List<MechanicalModelParameterConfidenceInterval> confidenceIntervals =
        [
            new(stiffnessCi, nameof(MaxwellConstitutiveParameters.Stiffness)),
            new(viscosityCi, nameof(MaxwellConstitutiveParameters.Viscosity))
        ];

        return CreateCurveFitOutput(
            segments,
            confidenceIntervals,
            constitutiveParameters,
            baseInput.AcceptedStrainRange,
            rampTimeConsideration,
            fitOutput.RSquared,
            fitOutput.ResidualSumOfSquares,
            fitOutput.Iterations);
    }

    private static double[] EstimateInitialParameters(CurveSegment[] segments)
    {
        CurveSegment relaxation = segments.First(static s => s.Type is SegmentType.Relaxation);

        double initialStrain = relaxation.ExperimentalStrain[0];
        double initialStress = relaxation.ExperimentalStress[0];
        double initialStiffness = Math.Clamp(initialStress / initialStrain, 1e-3, 1e5);

        double duration = relaxation.TimePoints[^1] - relaxation.TimePoints[0];
        double finalStress = relaxation.ExperimentalStress[^1];
        double initialTau = initialStress > finalStress && finalStress > 0.0
            ? Math.Clamp(duration / Math.Log(initialStress / finalStress), 1e-2, 1e5)
            : 10.0;

        double initialViscosity = Math.Clamp(initialStiffness * initialTau, 1e-3, 1e8);
        return [initialStiffness, initialViscosity];
    }
}
