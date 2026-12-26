using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExtensionMethods;
using System.Runtime.CompilerServices;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.QuasiLinear;

/// <summary>
/// Shared base step for quasi-linear viscoelastic (QLV) models (<c>Fung</c> and <c>SimplifiedFung</c>).
/// Executes three calibrations per validated cycle (<c>[Ramp, Relaxation]</c>, <c>[Ramp, Relaxation, Descent]</c>, or <c>[Ramp, Relaxation, Descent, Recovery]</c>):
/// sequential <c>Relaxation</c>-only (<see cref="RampTimeConsideration.Disregard"/>),
/// sequential <c>[Ramp, Relaxation]</c> (<see cref="RampTimeConsideration.ConsiderWithoutViscoelasticEffect"/>),
/// and coarse-to-fine (<c>1000× → 100× → 10× → 1×</c>) global hereditary regression across the full cycle (<see cref="RampTimeConsideration.ConsiderWithViscoelasticEffect"/>).
/// </summary>
/// <typeparam name="TConstitutiveParameters">Concrete QLV constitutive parameters type.</typeparam>
/// <typeparam name="TReducedRelaxationFunction">Concrete reduced relaxation function type.</typeparam>
/// <param name="mechanicalModelCalculator">Constitutive model calculator.</param>
/// <param name="curveFitter">Curve optimization engine.</param>
/// <param name="goodnessOfFitCalculator">Goodness-of-fit metrics calculator.</param>
/// <param name="targetRSquared">Target coefficient of determination (R²).</param>
/// <param name="confidenceLevel">Desired confidence level for parameter intervals. Defaults to 0.95.</param>
/// <param name="coarseTimeStepScales">Optional coarse-to-fine time-step scale multipliers. When <see langword="null"/>, defaults to the step base values.</param>
public abstract class QuasiLinearCurveFitterStepBase<TConstitutiveParameters, TReducedRelaxationFunction>(
    IQuasiLinearModelCalculator<TConstitutiveParameters, TReducedRelaxationFunction> mechanicalModelCalculator,
    ICurveFitter curveFitter,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    double targetRSquared,
    double confidenceLevel = 0.95,
    IReadOnlyList<double>? coarseTimeStepScales = null)
    : MechanicalModelCurveFitterStepBase(goodnessOfFitCalculator, targetRSquared, confidenceLevel, coarseTimeStepScales), ISingleCycleCurveFitterStep
    where TConstitutiveParameters : QuasiLinearConstitutiveParameters<TReducedRelaxationFunction>, new()
    where TReducedRelaxationFunction : class
{
    private static readonly double[] RampLowerBounds = [1e-6, 0.0];
    private static readonly double[] RampUpperBounds = [1e6, 100.0];
    private static readonly double[] RampInitialParameters = [1.0, 1.0];
    private static readonly SegmentType[] RampAndRelaxationSegments = [SegmentType.Ramp, SegmentType.Relaxation];

    /// <inheritdoc />
    protected override LoadResponseRelationship LoadResponseRelationship => LoadResponseRelationship.StressStrain;

    /// <inheritdoc />
    protected override ViscoelasticEffect ViscoelasticEffect => ViscoelasticEffect.Relaxation;

    /// <inheritdoc />
    public async IAsyncEnumerable<MechanicalModelCurveFitOutput> ExecuteAsync(CurveCycle cycle, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        foreach (MechanicalModelCurveFitOutput output in FitSequential(cycle, cancellationToken))
            yield return output;

        yield return FitGlobal(cycle, cancellationToken);

        await Task.CompletedTask;
    }

    /// <summary>
    /// Executes the sequential QLV calibrations: (a) elastic constants (<c>A, B</c>) on <c>Ramp</c>,
    /// (b) reduced relaxation parameters on <c>Relaxation</c> normalized to <c>t = 0</c> with <see cref="RampTimeConsideration.Disregard"/>, and
    /// (c) reduced relaxation parameters on <c>Relaxation</c> using the <c>[Ramp, Relaxation]</c> strain history with
    /// <see cref="RampTimeConsideration.ConsiderWithoutViscoelasticEffect"/>, evaluating metrics over <c>[Ramp, Relaxation]</c>.
    /// </summary>
    private IEnumerable<MechanicalModelCurveFitOutput> FitSequential(CurveCycle cycle, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        CurveSegment ramp = cycle.Ramp;
        CurveSegment relaxation = cycle.Relaxation;
        double rampTime = cycle.RampTime;

        // (a) Fit elastic constants (A, B) on the ramp trajectory.
        MechanicalModelInput<TConstitutiveParameters> rampBaseInput = CreateModelInput<TConstitutiveParameters>(ramp, RampTimeConsideration.ConsiderWithoutViscoelasticEffect, rampTime);
        CurveFitInput rampInput = CreateFitInput(
            ramp.TimePoints,
            ramp.ExperimentalStress,
            CreateModelEvaluator(rampBaseInput, CreateElasticOnlyParameters, mechanicalModelCalculator.CalculateElasticResponse),
            RampLowerBounds,
            RampUpperBounds,
            RampInitialParameters);

        CurveFitOutput rampOutput = curveFitter.Fit(rampInput);
        double fittedA = rampOutput.OptimizedParameters[0];
        double fittedB = rampOutput.OptimizedParameters[1];

        // (b) With (A, B) frozen, fit reduced relaxation parameters on a local t = 0 copy of Relaxation disregarding the ramp time.
        CurveSegment normalizedRelaxation = relaxation.ShiftTimePoints(-relaxation.TimePoints.Span[0]);
        MechanicalModelInput<TConstitutiveParameters> relaxationWithoutRampInput = CreateModelInput<TConstitutiveParameters>(normalizedRelaxation, RampTimeConsideration.Disregard);
        CurveFitOutput disregardCurveFitOutput = FitRelaxation(normalizedRelaxation, relaxationWithoutRampInput, fittedA, fittedB);
        yield return CreateCurveFitOutput(
            [relaxation],
            BuildConfidenceIntervals(rampOutput.ConfidenceIntervals[0], rampOutput.ConfidenceIntervals[1], disregardCurveFitOutput.ConfidenceIntervals),
            CreateConstitutiveParameters(fittedA, fittedB, CreateReducedRelaxationFunction(disregardCurveFitOutput.OptimizedParameters)),
            disregardCurveFitOutput,
            relaxationWithoutRampInput.AcceptedStrainRange,
            relaxationWithoutRampInput.RampTimeConsideration);

        // (c) With (A, B) frozen, fit reduced relaxation parameters on Relaxation using the normalized [Ramp, Relaxation] strain history.
        CurveCycle rampAndRelaxationCycle = cycle.Filter(RampAndRelaxationSegments)!;
        CurveSegment combinedSegment = rampAndRelaxationCycle.Combined;
        MechanicalModelInput<TConstitutiveParameters> combinedBaseInput = CreateModelInput<TConstitutiveParameters>(combinedSegment, RampTimeConsideration.ConsiderWithoutViscoelasticEffect, rampTime);
        CurveFitOutput considerCurveFitOutput = FitRelaxation(rampAndRelaxationCycle.Relaxation, combinedBaseInput, fittedA, fittedB);

        TConstitutiveParameters constitutiveParameters = CreateConstitutiveParameters(fittedA, fittedB, CreateReducedRelaxationFunction(considerCurveFitOutput.OptimizedParameters));
        GoodnessOfFitMetrics goodnessOfFitMetrics = EvaluateFit(mechanicalModelCalculator, combinedBaseInput, combinedSegment, constitutiveParameters, considerCurveFitOutput.OptimizedParameters.Length + 2);

        yield return CreateCurveFitOutput(
            [ramp, relaxation],
            BuildConfidenceIntervals(rampOutput.ConfidenceIntervals[0], rampOutput.ConfidenceIntervals[1], considerCurveFitOutput.ConfidenceIntervals),
            constitutiveParameters,
            goodnessOfFitMetrics,
            combinedBaseInput.AcceptedStrainRange,
            combinedBaseInput.RampTimeConsideration,
            rampOutput.Iterations + considerCurveFitOutput.Iterations);
    }

    private CurveFitOutput FitRelaxation(CurveSegment relaxation, MechanicalModelInput<TConstitutiveParameters> relaxationBaseInput, double fittedA, double fittedB)
    {
        double[] relaxationLower = GetRelaxationLowerBounds();
        double[] relaxationUpper = GetRelaxationUpperBounds();

        CurveFitInput relaxationInput = CreateFitInput(
            relaxation.TimePoints,
            relaxation.ExperimentalStress,
            CreateModelEvaluator(
                relaxationBaseInput,
                parameters => CreateConstitutiveParameters(fittedA, fittedB, CreateReducedRelaxationFunction(parameters)),
                mechanicalModelCalculator.CalculateStress),
            relaxationLower,
            relaxationUpper,
            Clamp(EstimateInitialRelaxationParameters(relaxation), relaxationLower, relaxationUpper));

        return curveFitter.Fit(relaxationInput);
    }

    /// <summary>
    /// Fits the full combined cycle globally under <see cref="RampTimeConsideration.ConsiderWithViscoelasticEffect"/>
    /// using coarse-to-fine temporal refinement (<c>1000× → 100× → 10× → 1×</c>),
    /// feeding each stage's clamped output as the next stage's initial parameters.
    /// </summary>
    private MechanicalModelCurveFitOutput FitGlobal(CurveCycle cycle, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        double[] lowerBounds = [.. RampLowerBounds, .. GetRelaxationLowerBounds()];
        double[] upperBounds = [.. RampUpperBounds, .. GetRelaxationUpperBounds()];
        double[] currentParameters = Clamp([.. RampInitialParameters, .. EstimateInitialRelaxationParameters(cycle.Relaxation)], lowerBounds, upperBounds);

        List<CurveCycle> stages = BuildCoarseToFineStages(cycle);
        MechanicalModelInput<TConstitutiveParameters>? lastBaseInput = null;
        CurveFitOutput? lastOutput = null;
        int totalIterations = 0;

        for (int stageIndex = 0; stageIndex < stages.Count; stageIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            CurveCycle stageCycle = stages[stageIndex];
            CurveSegment stageCombined = stageCycle.Combined;
            lastBaseInput = CreateModelInput<TConstitutiveParameters>(stageCombined, RampTimeConsideration.ConsiderWithViscoelasticEffect, stageCycle.RampTime);

            CurveFitInput stageInput = CreateFitInput(
                stageCombined.TimePoints,
                stageCombined.ExperimentalStress,
                CreateModelEvaluator(lastBaseInput, CreateFullConstitutiveParameters, mechanicalModelCalculator.CalculateStress),
                lowerBounds,
                upperBounds,
                currentParameters);

            lastOutput = curveFitter.Fit(stageInput);
            totalIterations += lastOutput.Iterations;
            currentParameters = Clamp(lastOutput.OptimizedParameters, lowerBounds, upperBounds);
        }

        CurveFitOutput finalOutput = lastOutput!;
        TConstitutiveParameters constitutiveParameters = CreateFullConstitutiveParameters(finalOutput.OptimizedParameters);
        List<MechanicalModelParameterConfidenceInterval> confidenceIntervals = BuildConfidenceIntervals(finalOutput.ConfidenceIntervals[0], finalOutput.ConfidenceIntervals[1], finalOutput.ConfidenceIntervals, 2);

        return CreateCurveFitOutput(
            cycle.Segments,
            confidenceIntervals,
            constitutiveParameters,
            finalOutput.GoodnessOfFit,
            lastBaseInput!.AcceptedStrainRange,
            RampTimeConsideration.ConsiderWithViscoelasticEffect,
            totalIterations);
    }

    protected abstract double[] GetRelaxationLowerBounds();

    protected abstract double[] GetRelaxationUpperBounds();

    protected abstract double[] EstimateInitialRelaxationParameters(CurveSegment relaxation);

    protected abstract TReducedRelaxationFunction CreateReducedRelaxationFunction(IReadOnlyList<double> relaxationValues);

    protected abstract IReadOnlyList<MechanicalModelParameterConfidenceInterval> BuildRelaxationConfidenceIntervals(IReadOnlyList<ParameterConfidenceInterval> rawConfidenceIntervals, int startIndex);

    private CurveFitInput CreateFitInput(ReadOnlyMemory<double> independentTimes, ReadOnlyMemory<double> dependentStress, Func<double[], double[], double> calculate, double[] lowerBounds, double[] upperBounds, double[] initialParameters) => new()
    {
        IndependentVariables = [independentTimes],
        DependentVariable = dependentStress,
        Calculate = calculate,
        LowerBounds = lowerBounds,
        UpperBounds = upperBounds,
        InitialParameters = initialParameters,
        Profile = CurveFitProfile.Automatic,
        TargetRSquared = TargetRSquared,
        ConfidenceLevel = ConfidenceLevel
    };

    private static TConstitutiveParameters CreateElasticOnlyParameters(double[] parameters) => new()
    {
        ElasticStressConstant = parameters[0],
        ElasticPowerConstant = parameters[1]
    };

    private static TConstitutiveParameters CreateConstitutiveParameters(double elasticStressConstant, double elasticPowerConstant, TReducedRelaxationFunction reducedRelaxationFunction) => new()
    {
        ElasticStressConstant = elasticStressConstant,
        ElasticPowerConstant = elasticPowerConstant,
        ReducedRelaxationFunction = reducedRelaxationFunction
    };

    private TConstitutiveParameters CreateFullConstitutiveParameters(double[] parameters) => CreateConstitutiveParameters(parameters[0], parameters[1], CreateReducedRelaxationFunction(parameters[2..]));

    private List<MechanicalModelParameterConfidenceInterval> BuildConfidenceIntervals(
        ParameterConfidenceInterval elasticStressConfidenceInterval, 
        ParameterConfidenceInterval elasticPowerConfidenceInterval, 
        IReadOnlyList<ParameterConfidenceInterval> relaxationConfidenceIntervals, 
        int relaxationStartIndex = 0)
    {
        List<MechanicalModelParameterConfidenceInterval> confidenceIntervals =
        [
            new(nameof(QuasiLinearConstitutiveParameters<>.ElasticStressConstant), elasticStressConfidenceInterval),
            new(nameof(QuasiLinearConstitutiveParameters<>.ElasticPowerConstant), elasticPowerConfidenceInterval)
        ];

        foreach (MechanicalModelParameterConfidenceInterval relaxationConfidenceInterval in BuildRelaxationConfidenceIntervals(relaxationConfidenceIntervals, relaxationStartIndex))
            confidenceIntervals.Add(relaxationConfidenceInterval with { Index = confidenceIntervals.Count });

        return confidenceIntervals;
    }

    private static double[] Clamp(double[] source, double[] lowerBounds, double[] upperBounds)
    {
        double[] clamped = new double[source.Length];
        for (int i = 0; i < source.Length; i++)
            clamped[i] = Math.Clamp(source[i], lowerBounds[i], upperBounds[i]);

        return clamped;
    }
}
