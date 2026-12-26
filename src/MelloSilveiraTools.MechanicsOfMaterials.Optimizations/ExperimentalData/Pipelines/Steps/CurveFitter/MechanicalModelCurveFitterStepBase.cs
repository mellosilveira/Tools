using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExtensionMethods;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Abstract base class for curve fitting pipeline steps targeting mechanical constitutive models.
/// Implements <see cref="IMechanicalModelCurveFitterStep"/> and centralizes segment combination,
/// constitutive input interpolation, and output metric construction.
/// </summary>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetRSquared">Mandatory target coefficient of determination (R²) specified by the user.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
/// <param name="coarseTimeStepScales">Optional coarse-to-fine time-step scale multipliers. When <see langword="null"/>, defaults to <c>[1000.0, 100.0, 10.0]</c>.</param>
public abstract class MechanicalModelCurveFitterStepBase(
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    double targetRSquared,
    double confidenceLevel = 0.95,
    IReadOnlyList<double>? coarseTimeStepScales = null) : IMechanicalModelCurveFitterStep
{
    private const int MinPointsPerStageSegment = 5;
    private static readonly double[] DefaultCoarseTimeStepScales = [1000.0, 100.0, 10.0];

    /// <inheritdoc />
    public string Name => GetType().Name;

    /// <summary>
    /// Gets the user-specified target coefficient of determination (R²) for optimization routines.
    /// </summary>
    public double TargetRSquared { get; } = targetRSquared;

    /// <summary>
    /// Gets the desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.
    /// </summary>
    public double ConfidenceLevel { get; } = confidenceLevel;

    /// <summary>
    /// Gets the coarse-to-fine time-step scale multipliers used by <see cref="BuildCoarseToFineStages"/>.
    /// </summary>
    public IReadOnlyList<double> CoarseTimeStepScales { get; } = coarseTimeStepScales ?? DefaultCoarseTimeStepScales;

    /// <summary>
    /// Gets the goodness-of-fit calculator shared with derived steps.
    /// </summary>
    protected IGoodnessOfFitCalculator GoodnessOfFitCalculator { get; } = goodnessOfFitCalculator;

    /// <summary>
    /// Gets the name of the mechanical model.
    /// </summary>
    protected abstract string MechanicalModelName { get; }

    /// <summary>
    /// Gets the load-response relationship for the model.
    /// </summary>
    protected abstract LoadResponseRelationship LoadResponseRelationship { get; }

    /// <summary>
    /// Gets the viscoelastic effect for the model.
    /// </summary>
    protected abstract ViscoelasticEffect ViscoelasticEffect { get; }

    /// <summary>
    /// Constructs a strongly-typed <see cref="MechanicalModelInput{TConstitutiveParameters}"/> instance from a curve segment and constitutive parameters,
    /// wrapping the segment's experimental strain trajectory in a <see cref="GenericFunction"/> instance for exact temporal evaluation.
    /// </summary>
    /// <typeparam name="TConstitutiveParameters">The concrete constitutive parameters type.</typeparam>
    /// <param name="segment">The experimental segment providing time points, strain, and stress boundary data.</param>
    /// <param name="rampTimeConsideration">The loading ramp consideration strategy.</param>
    /// <param name="rampTime">Optional loading ramp duration.</param>
    /// <returns>A populated model input ready for numerical evaluation.</returns>
    protected MechanicalModelInput<TConstitutiveParameters> CreateModelInput<TConstitutiveParameters>(CurveSegment segment, RampTimeConsideration rampTimeConsideration = RampTimeConsideration.Disregard, double? rampTime = null) where TConstitutiveParameters : ConstitutiveParameters
    {
        ReadOnlySpan<double> times = segment.TimePoints.Span;
        double initialTime = times[0];
        double finalTime = times[^1];
        double timeSpan = finalTime - initialTime;

        return new()
        {
            MechanicalModelName = MechanicalModelName,
            AcceptedStrainRange = segment.GetAcceptedStrainRange(),
            LoadResponseRelationship = LoadResponseRelationship,
            ViscoelasticEffect = ViscoelasticEffect,
            RampTimeConsideration = rampTimeConsideration,
            RampTime = rampTime,
            Strain = CreateInterpolatedParameter(segment.TimePoints, segment.ExperimentalStrain),
            Stress = new MechanicalParameter(segment.ExperimentalStress.Span[0]),
            TimeStep = CalculateIntegrationTimeStep(times, timeSpan, rampTime),
            ConstitutiveParameters = default!,
        };
    }

    /// <summary>
    /// Creates a new <see cref="MechanicalModelCurveFitOutput"/> with model metadata, statistical comparison metrics (<c>R²</c>, <c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, <c>BIC</c>, <c>RSS</c>, <c>TSS</c>),
    /// and parameter confidence intervals.
    /// </summary>
    /// <param name="segments">Experimental segments covered by the fitted output.</param>
    /// <param name="confidenceIntervals">Labeled parameter confidence intervals.</param>
    /// <param name="constitutiveParameters">Fitted constitutive parameter object.</param>
    /// <param name="acceptedRange">Valid strain operating range.</param>
    /// <param name="rampTimeConsideration">Ramp-time integration strategy applied during fitting.</param>
    /// <param name="residualSumOfSquares">Residual sum of squares.</param>
    /// <param name="totalSumOfSquares">Total sum of squares of the observed dependent variable.</param>
    /// <param name="iterations">Total optimizer iterations performed.</param>
    /// <returns>A fully populated <see cref="MechanicalModelCurveFitOutput"/>.</returns>
    protected MechanicalModelCurveFitOutput CreateCurveFitOutput(
        IReadOnlyList<CurveSegment> segments,
        IReadOnlyList<MechanicalModelParameterConfidenceInterval> confidenceIntervals,
        ConstitutiveParameters constitutiveParameters,
        AcceptedRange acceptedRange,
        RampTimeConsideration rampTimeConsideration,
        double residualSumOfSquares,
        double totalSumOfSquares,
        int iterations)
    {
        int sampleCount = 0;
        for (int i = 0; i < segments.Count; i++)
            sampleCount += segments[i].TimePoints.Length;
        int parameterCount = confidenceIntervals.Count;
        GoodnessOfFitMetrics metrics = GoodnessOfFitCalculator.CalculateFromResidualSumOfSquares(residualSumOfSquares, totalSumOfSquares, sampleCount, parameterCount);

        return new(
            segments,
            confidenceIntervals,
            constitutiveParameters,
            metrics,
            acceptedRange,
            LoadResponseRelationship,
            ViscoelasticEffect,
            rampTimeConsideration,
            iterations);
    }

    /// <summary>
    /// Creates a new <see cref="MechanicalModelCurveFitOutput"/> using precomputed goodness-of-fit metrics and model metadata.
    /// </summary>
    /// <param name="segments">Experimental segments covered by the fitted output.</param>
    /// <param name="confidenceIntervals">Labeled parameter confidence intervals.</param>
    /// <param name="constitutiveParameters">Fitted constitutive parameter object.</param>
    /// <param name="goodnessOfFitMetrics">Goodness-of-fit metrics.</param>
    /// <param name="acceptedRange">Valid strain operating range.</param>
    /// <param name="rampTimeConsideration">Ramp-time integration strategy applied during fitting.</param>
    /// <param name="iterations">Number of iterations performed during fitting.</param>
    /// <returns>A fully populated <see cref="MechanicalModelCurveFitOutput"/>.</returns>
    protected MechanicalModelCurveFitOutput CreateCurveFitOutput(
        IReadOnlyList<CurveSegment> segments,
        IReadOnlyList<MechanicalModelParameterConfidenceInterval> confidenceIntervals,
        ConstitutiveParameters constitutiveParameters,
        GoodnessOfFitMetrics goodnessOfFitMetrics,
        AcceptedRange acceptedRange,
        RampTimeConsideration rampTimeConsideration,
        int iterations) => new(
            segments,
            confidenceIntervals,
            constitutiveParameters,
            goodnessOfFitMetrics,
            acceptedRange,
            LoadResponseRelationship,
            ViscoelasticEffect,
            rampTimeConsideration,
            iterations);

    /// <summary>
    /// Creates a new <see cref="MechanicalModelCurveFitOutput"/> using precomputed goodness-of-fit metrics and model metadata.
    /// </summary>
    /// <param name="segments">Experimental segments covered by the fitted output.</param>
    /// <param name="confidenceIntervals">Labeled parameter confidence intervals.</param>
    /// <param name="constitutiveParameters">Fitted constitutive parameter object.</param>
    /// <param name="curveFitOutput">The output from the curve fitting process.</param>
    /// <param name="acceptedRange">Valid strain operating range.</param>
    /// <param name="rampTimeConsideration">Ramp-time integration strategy applied during fitting.</param>
    /// <returns>A fully populated <see cref="MechanicalModelCurveFitOutput"/>.</returns>
    protected MechanicalModelCurveFitOutput CreateCurveFitOutput(
        IReadOnlyList<CurveSegment> segments,
        IReadOnlyList<MechanicalModelParameterConfidenceInterval> confidenceIntervals,
        ConstitutiveParameters constitutiveParameters,
        CurveFitOutput curveFitOutput,
        AcceptedRange acceptedRange,
        RampTimeConsideration rampTimeConsideration)
        => CreateCurveFitOutput(segments, confidenceIntervals, constitutiveParameters, curveFitOutput.GoodnessOfFit, acceptedRange, rampTimeConsideration, curveFitOutput.Iterations);

    /// <summary>
    /// Creates a thread-safe per-fit model evaluator that caches the constructed <see cref="MechanicalModelInput{TConstitutiveParameters}"/>
    /// across sample points sharing the same parameter vector during an objective-function evaluation.
    /// </summary>
    /// <typeparam name="TConstitutiveParameters">The concrete constitutive parameters type.</typeparam>
    /// <param name="baseInput">Template model input holding geometry, strain trajectory, and integration settings.</param>
    /// <param name="buildParameters">Factory converting a parameter vector into <typeparamref name="TConstitutiveParameters"/>. Must not retain a reference to the passed array.</param>
    /// <param name="evaluate">Constitutive evaluator taking the cached input and independent time coordinate.</param>
    /// <returns>A callback compatible with <see cref="CurveFitInput.Calculate"/>.</returns>
    protected static Func<double[], double[], double> CreateModelEvaluator<TConstitutiveParameters>(MechanicalModelInput<TConstitutiveParameters> baseInput, Func<double[], TConstitutiveParameters> buildParameters, Func<MechanicalModelInput<TConstitutiveParameters>, double, double> evaluate) where TConstitutiveParameters : ConstitutiveParameters
    {
        Lock cacheLock = new();
        EvaluatorCacheEntry<MechanicalModelInput<TConstitutiveParameters>>? cacheEntry = null;

        return (parameters, xValues) =>
        {
            ReadOnlySpan<double> parametersSpan = parameters.AsSpan();
            EvaluatorCacheEntry<MechanicalModelInput<TConstitutiveParameters>>? snapshot = Volatile.Read(ref cacheEntry);
            if (snapshot is null || !parametersSpan.SequenceEqual(snapshot.Parameters))
            {
                lock (cacheLock)
                {
                    snapshot = cacheEntry;
                    if (snapshot is null || !parametersSpan.SequenceEqual(snapshot.Parameters))
                    {
                        double[] candidateParams = parametersSpan.ToArray();
                        MechanicalModelInput<TConstitutiveParameters> candidateInput = baseInput with { ConstitutiveParameters = buildParameters(candidateParams) };
                        snapshot = new EvaluatorCacheEntry<MechanicalModelInput<TConstitutiveParameters>>(candidateParams, candidateInput);
                        Volatile.Write(ref cacheEntry, snapshot);
                    }
                }
            }

            return evaluate(snapshot.Value, xValues[0]);
        };
    }

    private sealed record EvaluatorCacheEntry<TValue>(double[] Parameters, TValue Value);

    /// <summary>
    /// Evaluates goodness-of-fit metrics (<c>R²</c>, <c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, <c>BIC</c>, <c>RSS</c>, <c>TSS</c>)
    /// for a fitted constitutive model over <paramref name="segment"/> without allocating a temporary <c>predicted[]</c> array.
    /// </summary>
    /// <typeparam name="TConstitutiveParameters">The concrete constitutive parameters type.</typeparam>
    /// <param name="mechanicalModelCalculator">The constitutive model calculator.</param>
    /// <param name="baseInput">Template model input holding geometry, strain trajectory, and integration settings.</param>
    /// <param name="segment">Experimental curve segment providing time points and observed stress values.</param>
    /// <param name="constitutiveParameters">Fitted constitutive parameters to evaluate.</param>
    /// <param name="parameterCount">Number of fitted free parameters.</param>
    /// <returns>Computed <see cref="GoodnessOfFitMetrics"/> for the segment.</returns>
    protected GoodnessOfFitMetrics EvaluateFit<TConstitutiveParameters>(
        IMechanicalModelCalculator<TConstitutiveParameters> mechanicalModelCalculator,
        MechanicalModelInput<TConstitutiveParameters> baseInput,
        CurveSegment segment,
        TConstitutiveParameters constitutiveParameters,
        int parameterCount)
        where TConstitutiveParameters : ConstitutiveParameters
    {
        MechanicalModelInput<TConstitutiveParameters> evaluationInput = baseInput with { ConstitutiveParameters = constitutiveParameters };

        return GoodnessOfFitCalculator.Calculate(
            segment.ExperimentalStress,
            (Calculator: mechanicalModelCalculator, Input: evaluationInput, Times: segment.TimePoints),
            static (state, i) => state.Calculator.CalculateStress(state.Input, state.Times.Span[i]),
            parameterCount);
    }

    /// <summary>
    /// Resolves the Student-t critical value implied by the first finite confidence interval with positive standard error.
    /// </summary>
    /// <param name="confidenceIntervals">Confidence intervals emitted by the curve fitter.</param>
    /// <returns>The inferred Student-t critical value, or <c>0.0</c> if unavailable.</returns>
    protected static double ResolveStudentTCriticalValue(IReadOnlyList<ParameterConfidenceInterval> confidenceIntervals)
    {
        foreach (ParameterConfidenceInterval ci in confidenceIntervals)
        {
            if (ci.StandardError > 0.0
                && double.IsFinite(ci.StandardError)
                && double.IsFinite(ci.UpperBound)
                && double.IsFinite(ci.Value))
            {
                double tCrit = (ci.UpperBound - ci.Value) / ci.StandardError;
                if (double.IsFinite(tCrit))
                    return tCrit;
            }
        }

        return 0.0;
    }

    /// <summary>
    /// Builds progressively denser cycle snapshots using <see cref="CoarseTimeStepScales"/> (defaults to <c>1000× → 100× → 10× → 1×</c>
    /// relative to <c>CalculateAverageTimeStep()</c>) so global hereditary optimization converges quickly on coarse grids before refining on the full dataset.
    /// Deduplicates stages whose point count does not strictly increase and always appends the full cycle last.
    /// </summary>
    /// <param name="cycle">Normalized full loading cycle to downsample across coarse-to-fine stages.</param>
    /// <returns>Ordered list of <see cref="CurveCycle"/> stages ending with <paramref name="cycle"/>.</returns>
    protected List<CurveCycle> BuildCoarseToFineStages(CurveCycle cycle)
    {
        int fullPointCount = cycle.Combined.TimePoints.Length;
        double averageTimeStep = cycle.Segments.CalculateAverageTimeStep();

        List<CurveCycle> stages = [];
        int previousPointCount = 0;
        foreach (double scale in CoarseTimeStepScales)
        {
            double step = averageTimeStep * scale;
            CurveSegment[] downsampled = new CurveSegment[cycle.Segments.Length];
            int stagePointCount = 0;
            for (int s = 0; s < cycle.Segments.Length; s++)
            {
                CurveSegment sampled = DownsampleSegment(cycle.Segments[s], step);
                downsampled[s] = sampled;
                stagePointCount += sampled.TimePoints.Length;
            }

            if (stagePointCount > previousPointCount && stagePointCount < fullPointCount)
            {
                stages.Add(CurveCycle.Create(downsampled));
                previousPointCount = stagePointCount;
            }
        }

        stages.Add(cycle);
        return stages;
    }

    /// <summary>
    /// Subsamples a segment keeping endpoints and at least <see cref="MinPointsPerStageSegment"/> points.
    /// Collects indices first so only one <see cref="List{T}"/> grows (instead of three parallel <c>double</c> lists),
    /// enabling a zero-allocation short-circuit when no points are dropped and a single exact-sized copy otherwise.
    /// </summary>
    private static CurveSegment DownsampleSegment(CurveSegment segment, double timeStep)
    {
        ReadOnlySpan<double> sourceTimes = segment.TimePoints.Span;
        ReadOnlySpan<double> sourceStrain = segment.ExperimentalStrain.Span;
        ReadOnlySpan<double> sourceStress = segment.ExperimentalStress.Span;
        int length = sourceTimes.Length;
        if (length <= MinPointsPerStageSegment)
            return segment;

        int estimatedCapacity = MinPointsPerStageSegment;
        if (timeStep > 0.0)
        {
            double duration = sourceTimes[^1] - sourceTimes[0];
            estimatedCapacity = Math.Clamp((int)(duration / timeStep) + 2, MinPointsPerStageSegment, length);
        }

        List<int> indices = new(estimatedCapacity) { 0 };
        int lastSelected = 0;
        for (int i = 1; i < length - 1; i++)
        {
            if (sourceTimes[i] - sourceTimes[lastSelected] >= timeStep)
            {
                indices.Add(i);
                lastSelected = i;
            }
        }

        indices.Add(length - 1);

        // When coarse spacing yields fewer than MinPointsPerStageSegment points, insert evenly spaced indices
        // and sort because appending after (length - 1) breaks the monotonic order required by TimePoints.
        if (indices.Count < MinPointsPerStageSegment)
        {
            double indexStep = (double)(length - 1) / (MinPointsPerStageSegment - 1);
            for (int k = 1; k < MinPointsPerStageSegment - 1; k++)
            {
                int candidate = Math.Clamp((int)Math.Round(k * indexStep), 0, length - 1);
                if (!indices.Contains(candidate))
                    indices.Add(candidate);
            }

            indices.Sort();
        }

        if (indices.Count >= length)
            return segment;

        int count = indices.Count;
        double[] timePoints = new double[count];
        double[] strain = new double[count];
        double[] stress = new double[count];
        for (int i = 0; i < count; i++)
        {
            int sourceIndex = indices[i];
            timePoints[i] = sourceTimes[sourceIndex];
            strain[i] = sourceStrain[sourceIndex];
            stress[i] = sourceStress[sourceIndex];
        }

        return new()
        {
            Type = segment.Type,
            TimePoints = timePoints,
            ExperimentalStrain = strain,
            ExperimentalStress = stress
        };
    }

    private static double CalculateIntegrationTimeStep(ReadOnlySpan<double> timePoints, double timeSpan, double? rampTime)
    {
        if (timePoints.Length <= 1 || timeSpan <= 0.0)
            return 0.0;

        double minPositiveStep = timeSpan;
        for (int i = 1; i < timePoints.Length; i++)
        {
            double dt = timePoints[i] - timePoints[i - 1];
            if (dt > 0.0 && dt < minPositiveStep)
                minPositiveStep = dt;
        }

        double targetStep = Math.Max(minPositiveStep, timeSpan / 150.0);
        if (rampTime is > 0.0)
            targetStep = Math.Min(targetStep, rampTime.Value / 4.0);

        return targetStep;
    }

    private static MechanicalParameter CreateInterpolatedParameter(ReadOnlyMemory<double> timePoints, ReadOnlyMemory<double> values)
    {
        ReadOnlySpan<double> timeSpan = timePoints.Span;
        ReadOnlySpan<double> valueSpan = values.Span;
        double initialValue = valueSpan[0];

        bool hasActiveDerivative = false;
        double activeDerivativeStart = 0.0;
        double activeDerivativeEnd = 0.0;
        for (int i = 1; i < timeSpan.Length; i++)
        {
            if (valueSpan[i] == valueSpan[i - 1])
                continue;

            if (!hasActiveDerivative)
            {
                activeDerivativeStart = timeSpan[i - 1];
                hasActiveDerivative = true;
            }

            activeDerivativeEnd = timeSpan[i];
        }

        GenericFunction deltaExpression = new(
            null,
            null,
            time =>
            {
                double interpolatedValue = EvaluatePiecewiseLinear(timePoints.Span, values.Span, time);
                return interpolatedValue - initialValue;
            },
            time => EvaluatePiecewiseLinearDerivative(timePoints.Span, values.Span, time, hasActiveDerivative, activeDerivativeStart, activeDerivativeEnd));

        return new MechanicalParameter(initialValue, deltaExpression);
    }

    private static double EvaluatePiecewiseLinear(ReadOnlySpan<double> timePoints, ReadOnlySpan<double> values, double time)
    {
        if (time <= timePoints[0])
            return values[0];

        if (time >= timePoints[^1])
            return values[^1];

        int index = timePoints.BinarySearch(time);
        if (index >= 0)
            return values[index];

        int upperIndex = ~index;
        int lowerIndex = upperIndex - 1;
        double dt = timePoints[upperIndex] - timePoints[lowerIndex];
        if (dt <= 0.0)
            return values[lowerIndex];

        double fraction = (time - timePoints[lowerIndex]) / dt;
        return values[lowerIndex] + fraction * (values[upperIndex] - values[lowerIndex]);
    }

    private static double EvaluatePiecewiseLinearDerivative(ReadOnlySpan<double> timePoints, ReadOnlySpan<double> values, double time, bool hasActiveDerivative, double activeDerivativeStart, double activeDerivativeEnd)
    {
        if (!hasActiveDerivative || time < activeDerivativeStart || time > activeDerivativeEnd)
            return 0.0;

        int index = timePoints.BinarySearch(time);
        int lowerIndex;
        int upperIndex;
        if (index >= 0)
        {
            lowerIndex = index + 1 >= timePoints.Length ? index - 1 : index;
            upperIndex = lowerIndex + 1;
        }
        else
        {
            upperIndex = ~index;
            lowerIndex = upperIndex - 1;
        }

        double dt = timePoints[upperIndex] - timePoints[lowerIndex];
        return dt > 0.0 ? (values[upperIndex] - values[lowerIndex]) / dt : 0.0;
    }

    /// <inheritdoc />
    public virtual ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }
}
