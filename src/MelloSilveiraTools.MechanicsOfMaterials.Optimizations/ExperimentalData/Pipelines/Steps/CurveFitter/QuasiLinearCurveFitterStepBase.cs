using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Shared base step for quasi-linear viscoelastic (QLV) models (<c>Fung</c> and <c>SimplifiedFung</c>).
/// Implements:
/// <list type="bullet">
/// <item><description><c>[Ramp, Relaxation]</c> with <see cref="RampTimeConsideration.ConsiderWithoutViscoelasticEffect"/>: two-stage sequential fit (elastic ramp first, then reduced relaxation on grouped segments using the global stress equation).</description></item>
/// <item><description><c>[Ramp, Relaxation]</c> with <see cref="RampTimeConsideration.ConsiderWithViscoelasticEffect"/>, as well as <c>[Ramp, Relaxation, Descent]</c> and <c>[Ramp, Relaxation, Descent, Recovery]</c>: unified single-stage fit on grouped segments using the global stress equation.</description></item>
/// </list>
/// </summary>
/// <typeparam name="TConstitutiveParameters">Concrete QLV constitutive parameters type.</typeparam>
/// <typeparam name="TReducedRelaxationFunction">Concrete reduced relaxation function representation.</typeparam>
/// <param name="mechanicalModelCalculator">The QLV model calculator.</param>
/// <param name="curveFitter">Optimization engine for non-linear regression.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetSegments">Target segment types configured for fitting.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
public abstract class QuasiLinearCurveFitterStepBase<TConstitutiveParameters, TReducedRelaxationFunction>(
    IQuasiLinearModelCalculator<TConstitutiveParameters, TReducedRelaxationFunction> mechanicalModelCalculator,
    ICurveFitter curveFitter,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    IReadOnlyList<SegmentType> targetSegments,
    double targetRSquared,
    double confidenceLevel = 0.95)
    : MechanicalModelCurveFitterStepBase(goodnessOfFitCalculator, targetSegments, targetRSquared, confidenceLevel)
    where TConstitutiveParameters : QuasiLinearConstitutiveParameters<TReducedRelaxationFunction>, new()
    where TReducedRelaxationFunction : class
{
    private static readonly double[] RampLowerBounds = [1e-6, 0.0];
    private static readonly double[] RampUpperBounds = [1e6, 100.0];

    /// <inheritdoc />
    protected override LoadResponseRelationship LoadResponseRelationship => LoadResponseRelationship.StressStrain;

    /// <inheritdoc />
    protected override ViscoelasticEffect ViscoelasticEffect => ViscoelasticEffect.Relaxation;

    /// <summary>
    /// Gets the unity reduced relaxation function used during standalone elastic ramp initialization under <see cref="RampTimeConsideration.ConsiderWithoutViscoelasticEffect"/>.
    /// </summary>
    protected abstract TReducedRelaxationFunction NeutralReducedRelaxationFunction { get; }

    /// <summary>
    /// Returns lower bounds for the reduced relaxation optimization variables.
    /// </summary>
    protected abstract double[] GetRelaxationLowerBounds();

    /// <summary>
    /// Returns upper bounds for the reduced relaxation optimization variables.
    /// </summary>
    protected abstract double[] GetRelaxationUpperBounds();

    /// <summary>
    /// Estimates initial reduced relaxation optimization variables from the relaxation segment.
    /// </summary>
    protected abstract double[] EstimateInitialRelaxationParameters(CurveSegment relaxation);

    /// <summary>
    /// Optional domain constraint predicate evaluated on reduced relaxation optimization variables.
    /// </summary>
    protected virtual Func<double[], bool>? ValidateRelaxationParameters => null;

    /// <summary>
    /// Builds the concrete reduced relaxation function from optimized parameter values.
    /// </summary>
    protected abstract TReducedRelaxationFunction CreateReducedRelaxationFunction(IReadOnlyList<double> relaxationValues);

    /// <summary>
    /// Creates concrete constitutive parameters from elastic ramp constants and a reduced relaxation function.
    /// </summary>
    protected abstract TConstitutiveParameters CreateConstitutiveParameters(
        double elasticStressConstant,
        double elasticPowerConstant,
        TReducedRelaxationFunction reducedRelaxationFunction);

    /// <summary>
    /// Maps raw optimization confidence intervals starting at <paramref name="startIndex"/> into labeled model parameter intervals.
    /// </summary>
    protected abstract IReadOnlyList<MechanicalModelParameterConfidenceInterval> BuildRelaxationConfidenceIntervals(
        IReadOnlyList<ParameterConfidenceInterval> rawConfidenceIntervals,
        int startIndex);

    /// <inheritdoc />
    protected override IEnumerable<MechanicalModelCurveFitOutput> FitCycle(CurveSegment[] cycle)
    {
        if (cycle.Length == 2 && cycle[0].Type is SegmentType.Ramp && cycle[1].Type is SegmentType.Relaxation)
        {
            yield return FitSequentialWithoutViscoelasticEffect(cycle);
            yield return FitGlobalWithViscoelasticEffect(cycle);
            yield break;
        }

        if (cycle.Length >= 3 && cycle[0].Type is SegmentType.Ramp && cycle[1].Type is SegmentType.Relaxation)
        {
            yield return FitGlobalWithViscoelasticEffect(cycle);
        }
    }

    private MechanicalModelCurveFitOutput FitSequentialWithoutViscoelasticEffect(CurveSegment[] cycle)
    {
        CurveSegment ramp = cycle[0];
        CurveSegment relaxation = cycle[1];

        // (a) Fit elastic constants (c, a) on the ramp segment where G(t_eff = 0) = 1.
        (CurveSegment translatedRamp, double? rampOnlyDuration) = CombineSegments([ramp]);
        MechanicalModelInput<TConstitutiveParameters> rampBaseInput = CreateModelInput<TConstitutiveParameters>(
            translatedRamp,
            RampTimeConsideration.ConsiderWithoutViscoelasticEffect,
            rampOnlyDuration);

        CurveFitInput rampInput = new()
        {
            IndependentVariables = [translatedRamp.TimePoints],
            DependentVariable = translatedRamp.ExperimentalStress,
            Calculate = (parameters, xValues) =>
            {
                TConstitutiveParameters candidate = CreateConstitutiveParameters(parameters[0], parameters[1], NeutralReducedRelaxationFunction);
                MechanicalModelInput<TConstitutiveParameters> currentInput = rampBaseInput with { ConstitutiveParameters = candidate };
                return mechanicalModelCalculator.CalculateStress(currentInput, xValues[0]);
            },
            LowerBounds = RampLowerBounds,
            UpperBounds = RampUpperBounds,
            InitialParameters = EstimateRampInitialParameters(ramp),
            Profile = CurveFitProfile.Automatic,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        CurveFitOutput rampOutput = curveFitter.Fit(rampInput);
        double fittedC = rampOutput.ConfidenceIntervals[0].Value;
        double fittedA = rampOutput.ConfidenceIntervals[1].Value;

        // (b) With (c, a) fixed from step (a), fit reduced relaxation parameters on the grouped trajectory using global CalculateStress.
        (CurveSegment combinedSegment, double? combinedRampTime) = CombineSegments(cycle);
        MechanicalModelInput<TConstitutiveParameters> combinedBaseInput = CreateModelInput<TConstitutiveParameters>(
            combinedSegment,
            RampTimeConsideration.ConsiderWithoutViscoelasticEffect,
            combinedRampTime);

        CurveFitInput relaxationInput = new()
        {
            IndependentVariables = [combinedSegment.TimePoints],
            DependentVariable = combinedSegment.ExperimentalStress,
            Calculate = (parameters, xValues) =>
            {
                TReducedRelaxationFunction reducedFunction = CreateReducedRelaxationFunction(parameters);
                TConstitutiveParameters candidate = CreateConstitutiveParameters(fittedC, fittedA, reducedFunction);
                MechanicalModelInput<TConstitutiveParameters> currentInput = combinedBaseInput with { ConstitutiveParameters = candidate };
                return mechanicalModelCalculator.CalculateStress(currentInput, xValues[0]);
            },
            LowerBounds = GetRelaxationLowerBounds(),
            UpperBounds = GetRelaxationUpperBounds(),
            InitialParameters = EstimateInitialRelaxationParameters(relaxation),
            Profile = CurveFitProfile.Automatic,
            ValidateParameters = ValidateRelaxationParameters,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        CurveFitOutput relaxationOutput = curveFitter.Fit(relaxationInput);
        double[] relaxationValues = [.. relaxationOutput.ConfidenceIntervals.Select(static ci => ci.Value)];
        TReducedRelaxationFunction fittedRelaxation = CreateReducedRelaxationFunction(relaxationValues);
        TConstitutiveParameters constitutiveParameters = CreateConstitutiveParameters(fittedC, fittedA, fittedRelaxation);

        List<MechanicalModelParameterConfidenceInterval> confidenceIntervals =
        [
            new(rampOutput.ConfidenceIntervals[0], nameof(QuasiLinearConstitutiveParameters<TReducedRelaxationFunction>.ElasticStressConstant)),
            new(rampOutput.ConfidenceIntervals[1], nameof(QuasiLinearConstitutiveParameters<TReducedRelaxationFunction>.ElasticPowerConstant))
        ];

        foreach (MechanicalModelParameterConfidenceInterval relCi in BuildRelaxationConfidenceIntervals(relaxationOutput.ConfidenceIntervals, 0))
            confidenceIntervals.Add(relCi with { Index = confidenceIntervals.Count });

        AcceptedRange acceptedStrainRange = new(ramp.ExperimentalStrain[0], relaxation.ExperimentalStrain[^1]);
        return CreateCurveFitOutput(
            cycle,
            constitutiveParameters,
            acceptedStrainRange,
            RampTimeConsideration.ConsiderWithoutViscoelasticEffect,
            relaxationOutput.RSquared,
            relaxationOutput.ResidualSumOfSquares,
            rampOutput.Iterations + relaxationOutput.Iterations,
            confidenceIntervals,
            sampleCountOverride: combinedSegment.TimePoints.Length);
    }

    private MechanicalModelCurveFitOutput FitGlobalWithViscoelasticEffect(CurveSegment[] cycle)
    {
        (CurveSegment combinedSegment, double? rampTime) = CombineSegments(cycle);
        MechanicalModelInput<TConstitutiveParameters> baseInput = CreateModelInput<TConstitutiveParameters>(
            combinedSegment,
            RampTimeConsideration.ConsiderWithViscoelasticEffect,
            rampTime);

        double[] rampInitial = EstimateRampInitialParameters(cycle[0]);
        double[] relaxationInitial = EstimateInitialRelaxationParameters(cycle[1]);
        double[] lowerBounds = [.. RampLowerBounds, .. GetRelaxationLowerBounds()];
        double[] upperBounds = [.. RampUpperBounds, .. GetRelaxationUpperBounds()];
        double[] initialParameters = [.. rampInitial, .. relaxationInitial];

        Func<double[], bool>? validateRelaxation = ValidateRelaxationParameters;
        CurveFitInput globalInput = new()
        {
            IndependentVariables = [combinedSegment.TimePoints],
            DependentVariable = combinedSegment.ExperimentalStress,
            Calculate = (parameters, xValues) =>
            {
                double[] relaxationSlice = parameters[2..];
                TReducedRelaxationFunction reducedFunction = CreateReducedRelaxationFunction(relaxationSlice);
                TConstitutiveParameters candidate = CreateConstitutiveParameters(parameters[0], parameters[1], reducedFunction);
                MechanicalModelInput<TConstitutiveParameters> currentInput = baseInput with { ConstitutiveParameters = candidate };
                return mechanicalModelCalculator.CalculateStress(currentInput, xValues[0]);
            },
            LowerBounds = lowerBounds,
            UpperBounds = upperBounds,
            InitialParameters = initialParameters,
            Profile = CurveFitProfile.Automatic,
            ValidateParameters = validateRelaxation is null ? null : parameters => validateRelaxation(parameters[2..]),
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        CurveFitOutput globalOutput = curveFitter.Fit(globalInput);
        double fittedC = globalOutput.ConfidenceIntervals[0].Value;
        double fittedA = globalOutput.ConfidenceIntervals[1].Value;
        double[] relaxationValues = [.. globalOutput.ConfidenceIntervals.Skip(2).Select(static ci => ci.Value)];
        TReducedRelaxationFunction fittedRelaxation = CreateReducedRelaxationFunction(relaxationValues);
        TConstitutiveParameters constitutiveParameters = CreateConstitutiveParameters(fittedC, fittedA, fittedRelaxation);

        List<MechanicalModelParameterConfidenceInterval> confidenceIntervals =
        [
            new(globalOutput.ConfidenceIntervals[0], nameof(QuasiLinearConstitutiveParameters<TReducedRelaxationFunction>.ElasticStressConstant)),
            new(globalOutput.ConfidenceIntervals[1], nameof(QuasiLinearConstitutiveParameters<TReducedRelaxationFunction>.ElasticPowerConstant))
        ];

        foreach (MechanicalModelParameterConfidenceInterval relCi in BuildRelaxationConfidenceIntervals(globalOutput.ConfidenceIntervals, 2))
            confidenceIntervals.Add(relCi with { Index = confidenceIntervals.Count });

        AcceptedRange acceptedStrainRange = new(combinedSegment.ExperimentalStrain.Min(), combinedSegment.ExperimentalStrain.Max());
        return CreateCurveFitOutput(
            cycle,
            constitutiveParameters,
            acceptedStrainRange,
            RampTimeConsideration.ConsiderWithViscoelasticEffect,
            globalOutput.RSquared,
            globalOutput.ResidualSumOfSquares,
            globalOutput.Iterations,
            confidenceIntervals,
            sampleCountOverride: combinedSegment.TimePoints.Length);
    }

    private static double[] EstimateRampInitialParameters(CurveSegment ramp)
    {
        double initialPower = 1.0;
        double deltaStrain = Math.Max(ramp.ExperimentalStrain[^1] - ramp.ExperimentalStrain[0], 1e-6);
        double deltaStress = Math.Max(ramp.ExperimentalStress[^1] - ramp.ExperimentalStress[0], 1e-6);
        double initialStressConstant = Math.Clamp(deltaStress / Math.Max(Math.Exp(initialPower * deltaStrain) - 1.0, 1e-6), 1e-3, 1e5);
        return [initialStressConstant, initialPower];
    }
}
