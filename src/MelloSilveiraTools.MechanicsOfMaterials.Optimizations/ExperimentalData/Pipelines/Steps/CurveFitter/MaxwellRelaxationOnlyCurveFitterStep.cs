using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExtensionMethods;
using System.Runtime.CompilerServices;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Thread-safe. Implements <see cref="IMechanicalModelCurveFitterStep"/> for the linear
/// Maxwell viscoelastic model (relaxation-only curve fitting: <c>σ(t) = μ · ε₀ · e^(-t / (η / μ))</c>).
/// Implements <c>IPipelineStep</c> for telemetry.
/// </summary>
/// <param name="mechanicalModelCalculator">The calculator for Maxwell viscoelastic constitutive calculations.</param>
/// <param name="curveFitter">The optimization engine for non-linear regression.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
public sealed class MaxwellRelaxationOnlyCurveFitterStep(
    IMaxwellModelCalculator mechanicalModelCalculator,
    ICurveFitter curveFitter,
    double targetRSquared,
    double confidenceLevel = 0.95) : MechanicalModelCurveFitterStepBase(targetRSquared, confidenceLevel)
{
    // Parameter vector layout: [0] = Stiffness (μ, MPa), [1] = Viscosity (η, MPa·s).
    private static readonly double[] RelaxationLowerBounds = [1e-6, 1e-6];
    private static readonly double[] RelaxationUpperBounds = [1e6, 1e9];

    /// <inheritdoc />
    protected override string MechanicalModelName => nameof(MechanicalModel.Maxwell);

    /// <inheritdoc />
    protected override LoadResponseRelationship LoadResponseRelationship => LoadResponseRelationship.StressStrain;

    /// <inheritdoc />
    protected override ViscoelasticEffect ViscoelasticEffect => ViscoelasticEffect.Relaxation;

    /// <inheritdoc />
    public override async IAsyncEnumerable<MechanicalModelCurveFitOutput> ExecuteAsync(CurveSegment segment, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (segment.Type is SegmentType.Relaxation)
        {
            double[] relaxationTime = segment.TimePoints.TranslateToOrigin();
            double[] initialParameters = EstimateInitialParameters(relaxationTime, segment.ExperimentalStrain, segment.ExperimentalStress);
            CurveSegment translatedSegment = segment with { TimePoints = relaxationTime };
            MechanicalModelInput<MaxwellConstitutiveParameters> baseInput = CreateModelInput<MaxwellConstitutiveParameters>(translatedSegment);

            CurveFitInput relaxationInput = new()
            {
                IndependentVariables = [relaxationTime],
                DependentVariable = segment.ExperimentalStress,
                Calculate = (parameters, xValues) =>
                {
                    MaxwellConstitutiveParameters candidateParameters = new() { Stiffness = parameters[0], Viscosity = parameters[1] };
                    MechanicalModelInput<MaxwellConstitutiveParameters> currentInput = baseInput with { ConstitutiveParameters = candidateParameters };
                    return mechanicalModelCalculator.CalculateStress(currentInput, xValues[0]);
                },
                LowerBounds = RelaxationLowerBounds,
                UpperBounds = RelaxationUpperBounds,
                InitialParameters = initialParameters,
                Profile = CurveFitProfile.Standard,
                TargetRSquared = TargetRSquared,
                ConfidenceLevel = ConfidenceLevel
            };

            CurveFitOutput relaxationOutput = curveFitter.Fit(relaxationInput);
            MaxwellConstitutiveParameters constitutiveParameters = new() { Stiffness = relaxationOutput.Parameters[0].Value, Viscosity = relaxationOutput.Parameters[1].Value };

            AcceptedRange acceptedStrainRange = new(segment.ExperimentalStrain[0], segment.ExperimentalStrain[^1]);
            List<MechanicalModelParameterConfidenceInterval> parameterIntervals =
            [
                new(relaxationOutput.Parameters[0], nameof(MaxwellConstitutiveParameters.Stiffness)),
                new(relaxationOutput.Parameters[1], nameof(MaxwellConstitutiveParameters.Viscosity))
            ];

            yield return CreateCurveFitOutput(
                [segment],
                constitutiveParameters,
                acceptedStrainRange,
                relaxationOutput.RSquared,
                relaxationOutput.FinalError,
                relaxationOutput.Iterations,
                parameterIntervals);
        }

        await Task.CompletedTask;
    }

    private static double[] EstimateInitialParameters(double[] relaxationTime, double[] experimentalStrain, double[] experimentalStress)
    {
        double initialStrain = experimentalStrain[0];
        double initialStress = experimentalStress[0];
        double initialStiffness = Math.Clamp(initialStress / initialStrain, 1e-3, 1e5);

        double duration = relaxationTime[^1];
        double finalStress = experimentalStress[^1];

        double initialTau;
        if (duration > 0.0 && initialStress > finalStress)
        {
            double logDecay = Math.Log(initialStress / finalStress);
            initialTau = Math.Clamp(duration / logDecay, 1e-2, 1e5);
        }
        else
        {
            initialTau = 10.0;
        }

        double initialViscosity = Math.Clamp(initialStiffness * initialTau, 1e-3, 1e8);
        return [initialStiffness, initialViscosity];
    }
}
