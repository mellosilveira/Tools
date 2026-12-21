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
/// Executes two calibrations per validated cycle (<c>[Ramp, Relaxation]</c>, <c>[Ramp, Relaxation, Descent]</c>, or <c>[Ramp, Relaxation, Descent, Recovery]</c>):
/// sequential ramp/relaxation identification followed by full-cycle extrapolation (<see cref="RampTimeConsideration.ConsiderWithoutViscoelasticEffect"/>),
/// and coarse-to-fine (<c>1000× → 100× → 10× → 1×</c>) global hereditary regression (<see cref="RampTimeConsideration.ConsiderWithViscoelasticEffect"/>).
/// </summary>
public abstract class QuasiLinearCurveFitterStepBase<TConstitutiveParameters, TReducedRelaxationFunction>(
    IQuasiLinearModelCalculator<TConstitutiveParameters, TReducedRelaxationFunction> mechanicalModelCalculator,
    ICurveFitter curveFitter,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    double targetRSquared,
    double confidenceLevel = 0.95)
    : MechanicalModelCurveFitterStepBase(goodnessOfFitCalculator, targetRSquared, confidenceLevel)
    where TConstitutiveParameters : QuasiLinearConstitutiveParameters<TReducedRelaxationFunction>, new()
    where TReducedRelaxationFunction : class
{
    private const int MinPointsPerStageSegment = 5;
    private static readonly double[] CoarseTimeStepScales = [1000.0, 100.0, 10.0];
    private static readonly double[] RampLowerBounds = [1e-6, 0.0];
    private static readonly double[] RampUpperBounds = [1e6, 100.0];
    private static readonly double[] RampInitialParameters = [1.0, 1.0];

    /// <inheritdoc />
    protected override LoadResponseRelationship LoadResponseRelationship => LoadResponseRelationship.StressStrain;

    /// <inheritdoc />
    protected override ViscoelasticEffect ViscoelasticEffect => ViscoelasticEffect.Relaxation;

    /// <inheritdoc />
    public override async IAsyncEnumerable<MechanicalModelCurveFitOutput> ExecuteAsync(CurveSegment[] segments, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        yield return FitSequentialWithoutViscoelasticEffect(segments, cancellationToken);
        yield return FitGlobalWithViscoelasticEffect(segments, cancellationToken);

        await Task.CompletedTask;
    }

    /// <summary>
    /// Executes the sequential QLV calibration: (a) elastic constants on <c>Ramp</c>,
    /// (b) reduced relaxation parameters on <c>Relaxation</c> with <see cref="RampTimeConsideration.ConsiderWithoutViscoelasticEffect"/>,
    /// and (c) extrapolation of the fitted model across all segments of the cycle.
    /// </summary>
    protected MechanicalModelCurveFitOutput FitSequentialWithoutViscoelasticEffect(CurveSegment[] cycle, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        CurveSegment ramp = cycle[0];
        CurveSegment relaxation = cycle[1];
        double rampTime = ramp.TimePoints[^1] - ramp.TimePoints[0];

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
        double fittedA = rampOutput.ConfidenceIntervals[0].Value;
        double fittedB = rampOutput.ConfidenceIntervals[1].Value;

        // (b) With (A, B) frozen, fit reduced relaxation parameters on the Relaxation segment.
        MechanicalModelInput<TConstitutiveParameters> relaxationBaseInput = CreateModelInput<TConstitutiveParameters>(relaxation, RampTimeConsideration.ConsiderWithoutViscoelasticEffect, rampTime);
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

        CurveFitOutput relaxationOutput = curveFitter.Fit(relaxationInput);
        double[] relaxationValues = relaxationOutput.OptimizedParameters;

        // (c) Extrapolate (A, B, G) across every segment in the cycle.
        CurveSegment combinedSegment = cycle.Combine();
        MechanicalModelInput<TConstitutiveParameters> combinedSegmentsBaseInput = CreateModelInput<TConstitutiveParameters>(combinedSegment, RampTimeConsideration.ConsiderWithoutViscoelasticEffect, rampTime);
        (double fullCycleRSquared, double fullCycleRss) = EvaluateFullCycleFit(combinedSegmentsBaseInput, combinedSegment, fittedA, fittedB, relaxationValues);
        CycleFitResult result = new(
            rampOutput.ConfidenceIntervals[0],
            rampOutput.ConfidenceIntervals[1],
            relaxationValues,
            relaxationOutput.ConfidenceIntervals,
            0,
            fullCycleRSquared,
            fullCycleRss,
            rampOutput.Iterations + relaxationOutput.Iterations);

        return CreateQuasiLinearOutput(cycle, combinedSegment, RampTimeConsideration.ConsiderWithoutViscoelasticEffect, result);
    }

    /// <summary>
    /// Fits the full combined cycle globally under <see cref="RampTimeConsideration.ConsiderWithViscoelasticEffect"/>
    /// using coarse-to-fine temporal refinement (<c>1000× → 100× → 10× → 1×</c>),
    /// feeding each stage's clamped output as the next stage's initial parameters.
    /// </summary>
    protected MechanicalModelCurveFitOutput FitGlobalWithViscoelasticEffect(CurveSegment[] cycle, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        double[] lowerBounds = [.. RampLowerBounds, .. GetRelaxationLowerBounds()];
        double[] upperBounds = [.. RampUpperBounds, .. GetRelaxationUpperBounds()];
        double[] currentParameters = Clamp([.. RampInitialParameters, .. EstimateInitialRelaxationParameters(cycle[1])], lowerBounds, upperBounds);

        List<CurveSegment[]> stages = BuildCoarseToFineStages(cycle);
        CurveSegment finalCombinedSegment = cycle.Combine();
        CurveFitOutput? lastOutput = null;
        int totalIterations = 0;

        for (int stageIndex = 0; stageIndex < stages.Count; stageIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            CurveSegment[] stageCycle = stages[stageIndex];
            CurveSegment stageCombined = stageIndex == stages.Count - 1 ? finalCombinedSegment : stageCycle.Combine();
            double stageRampTime = stageCycle[0].TimePoints[^1] - stageCycle[0].TimePoints[0];

            CurveFitInput stageInput = CreateFitInput(
                stageCombined.TimePoints,
                stageCombined.ExperimentalStress,
                CreateModelEvaluator(
                    CreateModelInput<TConstitutiveParameters>(stageCombined, RampTimeConsideration.ConsiderWithViscoelasticEffect, stageRampTime),
                    CreateFullConstitutiveParameters,
                    mechanicalModelCalculator.CalculateStress),
                lowerBounds,
                upperBounds,
                currentParameters);

            lastOutput = curveFitter.Fit(stageInput);
            totalIterations += lastOutput.Iterations;
            currentParameters = Clamp(lastOutput.OptimizedParameters, lowerBounds, upperBounds);
        }

        CurveFitOutput finalOutput = lastOutput!;
        CycleFitResult result = new(
            finalOutput.ConfidenceIntervals[0],
            finalOutput.ConfidenceIntervals[1],
            [.. finalOutput.ConfidenceIntervals.Skip(2).Select(static ci => ci.Value)],
            finalOutput.ConfidenceIntervals,
            2,
            finalOutput.RSquared,
            finalOutput.ResidualSumOfSquares,
            totalIterations);

        return CreateQuasiLinearOutput(cycle, finalCombinedSegment, RampTimeConsideration.ConsiderWithViscoelasticEffect, result);
    }

    protected abstract double[] GetRelaxationLowerBounds();

    protected abstract double[] GetRelaxationUpperBounds();

    protected abstract double[] EstimateInitialRelaxationParameters(CurveSegment relaxation);

    protected abstract TReducedRelaxationFunction CreateReducedRelaxationFunction(IReadOnlyList<double> relaxationValues);

    protected abstract TConstitutiveParameters CreateConstitutiveParameters(double elasticStressConstant, double elasticPowerConstant, TReducedRelaxationFunction reducedRelaxationFunction);

    protected abstract IReadOnlyList<MechanicalModelParameterConfidenceInterval> BuildRelaxationConfidenceIntervals(IReadOnlyList<ParameterConfidenceInterval> rawConfidenceIntervals, int startIndex);

    private CurveFitInput CreateFitInput(double[] independentTimes, double[] dependentStress, Func<double[], double[], double> calculate, double[] lowerBounds, double[] upperBounds, double[] initialParameters) => new()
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

    private TConstitutiveParameters CreateFullConstitutiveParameters(double[] parameters) => CreateConstitutiveParameters(parameters[0], parameters[1], CreateReducedRelaxationFunction(parameters[2..]));

    private (double RSquared, double ResidualSumOfSquares) EvaluateFullCycleFit(MechanicalModelInput<TConstitutiveParameters> combinedBaseInput, CurveSegment combinedSegment, double elasticStressConstant, double elasticPowerConstant, IReadOnlyList<double> relaxationValues)
    {
        TReducedRelaxationFunction fittedRelaxation = CreateReducedRelaxationFunction(relaxationValues);
        TConstitutiveParameters fullParameters = CreateConstitutiveParameters(elasticStressConstant, elasticPowerConstant, fittedRelaxation);
        MechanicalModelInput<TConstitutiveParameters> evaluationInput = combinedBaseInput with { ConstitutiveParameters = fullParameters };

        double[] observed = combinedSegment.ExperimentalStress;
        double[] times = combinedSegment.TimePoints;
        double sumObserved = 0.0;
        double rss = 0.0;

        for (int i = 0; i < times.Length; i++)
        {
            sumObserved += observed[i];
            double residual = observed[i] - mechanicalModelCalculator.CalculateStress(evaluationInput, times[i]);
            rss += residual * residual;
        }

        double mean = sumObserved / observed.Length;
        double tss = 0.0;
        for (int i = 0; i < observed.Length; i++)
        {
            double deviation = observed[i] - mean;
            tss += deviation * deviation;
        }

        double rSquared = tss == 0.0 ? (rss == 0.0 ? 1.0 : 0.0) : 1.0 - (rss / tss);
        return (rSquared, rss);
    }

    private static Func<double[], double[], double> CreateModelEvaluator(MechanicalModelInput<TConstitutiveParameters> baseInput, Func<double[], TConstitutiveParameters> buildParameters, Func<MechanicalModelInput<TConstitutiveParameters>, double, double> evaluate)
    {
        double[]? lastParams = null;
        MechanicalModelInput<TConstitutiveParameters> lastInput = baseInput;

        return (parameters, xValues) =>
        {
            if (lastParams is null || !parameters.AsSpan().SequenceEqual(lastParams))
            {
                lastParams = [.. parameters];
                lastInput = baseInput with { ConstitutiveParameters = buildParameters(lastParams) };
            }

            return evaluate(lastInput, xValues[0]);
        };
    }

    private MechanicalModelCurveFitOutput CreateQuasiLinearOutput(CurveSegment[] cycle, CurveSegment combinedSegment, RampTimeConsideration rampTimeConsideration, CycleFitResult result)
    {
        TReducedRelaxationFunction fittedRelaxation = CreateReducedRelaxationFunction(result.RelaxationValues);
        TConstitutiveParameters constitutiveParameters = CreateConstitutiveParameters(result.ElasticStressCi.Value, result.ElasticPowerCi.Value, fittedRelaxation);

        List<MechanicalModelParameterConfidenceInterval> confidenceIntervals =
        [
            new(result.ElasticStressCi, nameof(QuasiLinearConstitutiveParameters<TReducedRelaxationFunction>.ElasticStressConstant)),
            new(result.ElasticPowerCi, nameof(QuasiLinearConstitutiveParameters<TReducedRelaxationFunction>.ElasticPowerConstant))
        ];

        foreach (MechanicalModelParameterConfidenceInterval relCi in BuildRelaxationConfidenceIntervals(result.RelaxationCis, result.RelaxationStartIndex))
            confidenceIntervals.Add(relCi with { Index = confidenceIntervals.Count });

        AcceptedRange acceptedStrainRange = new(combinedSegment.ExperimentalStrain.Min(), combinedSegment.ExperimentalStrain.Max());
        return CreateCurveFitOutput(cycle, confidenceIntervals, constitutiveParameters, acceptedStrainRange, rampTimeConsideration, result.RSquared, result.Rss, result.TotalIterations);
    }

    private static List<CurveSegment[]> BuildCoarseToFineStages(CurveSegment[] cycle)
    {
        int fullPointCount = cycle.Sum(static s => s.TimePoints.Length);
        double minDt = double.PositiveInfinity;
        foreach (CurveSegment segment in cycle)
        {
            for (int i = 1; i < segment.TimePoints.Length; i++)
            {
                double dt = segment.TimePoints[i] - segment.TimePoints[i - 1];
                if (dt > 0.0 && dt < minDt)
                    minDt = dt;
            }
        }

        List<CurveSegment[]> stages = [];
        if (double.IsFinite(minDt))
        {
            int previousPointCount = 0;
            foreach (double scale in CoarseTimeStepScales)
            {
                CurveSegment[] downsampled = Array.ConvertAll(cycle, segment => DownsampleSegment(segment, minDt * scale));
                int stagePointCount = downsampled.Sum(static s => s.TimePoints.Length);
                if (stagePointCount > previousPointCount && stagePointCount < fullPointCount)
                {
                    stages.Add(downsampled);
                    previousPointCount = stagePointCount;
                }
            }
        }

        stages.Add(cycle);
        return stages;
    }

    private static CurveSegment DownsampleSegment(CurveSegment segment, double stepDt)
    {
        int length = segment.TimePoints.Length;
        if (length <= MinPointsPerStageSegment || stepDt <= 0.0)
            return segment;

        SortedSet<int> indices = [0, length - 1];
        int lastSelected = 0;
        for (int i = 1; i < length - 1; i++)
        {
            if (segment.TimePoints[i] - segment.TimePoints[lastSelected] >= stepDt)
            {
                indices.Add(i);
                lastSelected = i;
            }
        }

        if (indices.Count < MinPointsPerStageSegment)
        {
            double indexStep = (double)(length - 1) / (MinPointsPerStageSegment - 1);
            for (int k = 1; k < MinPointsPerStageSegment - 1; k++)
                indices.Add(Math.Clamp((int)Math.Round(k * indexStep), 0, length - 1));
        }

        if (indices.Count >= length)
            return segment;

        int[] idx = [.. indices];
        return segment with
        {
            TimePoints = Array.ConvertAll(idx, i => segment.TimePoints[i]),
            ExperimentalStrain = Array.ConvertAll(idx, i => segment.ExperimentalStrain[i]),
            ExperimentalStress = Array.ConvertAll(idx, i => segment.ExperimentalStress[i])
        };
    }

    private static double[] Clamp(double[] source, double[] lowerBounds, double[] upperBounds)
    {
        double[] clamped = new double[source.Length];
        for (int i = 0; i < source.Length; i++)
            clamped[i] = Math.Clamp(source[i], lowerBounds[i], upperBounds[i]);

        return clamped;
    }

    private readonly record struct CycleFitResult(
        ParameterConfidenceInterval ElasticStressCi,
        ParameterConfidenceInterval ElasticPowerCi,
        double[] RelaxationValues,
        IReadOnlyList<ParameterConfidenceInterval> RelaxationCis,
        int RelaxationStartIndex,
        double RSquared,
        double Rss,
        int TotalIterations);
}