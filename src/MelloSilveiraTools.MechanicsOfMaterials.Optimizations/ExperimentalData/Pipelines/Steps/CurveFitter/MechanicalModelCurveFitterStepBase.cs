using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using Microsoft.Extensions.Logging;
using System.Runtime.CompilerServices;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Abstract base class for curve fitting pipeline steps targeting mechanical constitutive models.
/// Implements <see cref="IMechanicalModelCurveFitterStep"/> and centralizes chronological segment cycle collection,
/// segment combination, constitutive input interpolation, and output metric construction.
/// </summary>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetSegments">Target segment types configured for fitting.</param>
/// <param name="targetRSquared">Mandatory target coefficient of determination (R²) specified by the user.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
public abstract class MechanicalModelCurveFitterStepBase(
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    IReadOnlyList<SegmentType> targetSegments,
    double targetRSquared,
    double confidenceLevel = 0.95) : IMechanicalModelCurveFitterStep
{
    private readonly List<CurveSegment> _currentCycle = [];
    private readonly List<CurveSegment[]> _completedCycles = [];

    /// <inheritdoc />
    public virtual string Name => GetType().Name;

    /// <summary>
    /// Gets the user-specified target coefficient of determination (R²) for optimization routines.
    /// </summary>
    public double TargetRSquared { get; } = targetRSquared;

    /// <summary>
    /// Gets the desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.
    /// </summary>
    public double ConfidenceLevel { get; } = confidenceLevel;

    /// <summary>
    /// Gets the chronologically ordered segment types forming one target cycle.
    /// </summary>
    protected IReadOnlyList<SegmentType> ExpectedCycle => targetSegments;

    /// <summary>
    /// Gets a value indicating whether completed cycles should be buffered until <see cref="SegmentType.Unknown"/> arrives
    /// (for multi-strain consolidation models such as Schapery and Modified Superposition Method).
    /// </summary>
    protected virtual bool AccumulateCyclesUntilEndOfStream => false;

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

    /// <inheritdoc />
    public async IAsyncEnumerable<MechanicalModelCurveFitOutput> ExecuteAsync(CurveSegment segment, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (targetSegments.Count == 0)
            yield break;

        if (segment.Type is SegmentType.Unknown)
        {
            _currentCycle.Clear();

            if (AccumulateCyclesUntilEndOfStream && _completedCycles.Count > 0)
            {
                CurveSegment[][] cycles = [.. _completedCycles];
                _completedCycles.Clear();

                foreach (MechanicalModelCurveFitOutput output in FitCollectedCycles(cycles, cancellationToken))
                    yield return output;
            }

            await Task.CompletedTask;
            yield break;
        }

        if (segment.Type != targetSegments[_currentCycle.Count])
        {
            _currentCycle.Clear();
            if (segment.Type != targetSegments[0])
            {
                await Task.CompletedTask;
                yield break;
            }
        }

        _currentCycle.Add(segment);
        if (_currentCycle.Count == targetSegments.Count)
        {
            CurveSegment[] completedCycle = [.. _currentCycle];
            _currentCycle.Clear();

            if (AccumulateCyclesUntilEndOfStream)
            {
                _completedCycles.Add(completedCycle);
            }
            else
            {
                foreach (MechanicalModelCurveFitOutput output in FitCycle(completedCycle))
                    yield return output;
            }
        }

        await Task.CompletedTask;
    }

    /// <summary>
    /// Fits a single completed cycle of target segments immediately (used by models without cross-strain consolidation).
    /// </summary>
    /// <param name="cycle">Chronologically ordered segments matching <see cref="ExpectedCycle"/>.</param>
    /// <returns>Zero or more fitted model outputs.</returns>
    protected virtual IEnumerable<MechanicalModelCurveFitOutput> FitCycle(CurveSegment[] cycle) => [];

    /// <summary>
    /// Fits all buffered cycles once the end-of-stream marker (<see cref="SegmentType.Unknown"/>) arrives.
    /// </summary>
    /// <param name="cycles">Buffered target segment cycles across one or more strain levels.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Fitted model outputs.</returns>
    protected virtual IEnumerable<MechanicalModelCurveFitOutput> FitCollectedCycles(IReadOnlyList<CurveSegment[]> cycles, CancellationToken cancellationToken) => [];

    /// <summary>
    /// Constructs a strongly-typed <see cref="MechanicalModelInput{TConstitutiveParameters}"/> instance from a curve segment and constitutive parameters,
    /// wrapping the segment's experimental strain trajectory in a <see cref="GenericFunction"/> instance for exact temporal evaluation.
    /// </summary>
    /// <typeparam name="TConstitutiveParameters">The concrete constitutive parameters type.</typeparam>
    /// <param name="segment">The experimental segment providing time points, strain, and stress boundary data.</param>
    /// <param name="rampTimeConsideration">The loading ramp consideration strategy.</param>
    /// <param name="rampTime">Optional loading ramp duration.</param>
    /// <returns>A populated model input ready for numerical evaluation.</returns>
    protected MechanicalModelInput<TConstitutiveParameters> CreateModelInput<TConstitutiveParameters>(
        CurveSegment segment,
        RampTimeConsideration rampTimeConsideration = RampTimeConsideration.Disregard,
        double? rampTime = null) where TConstitutiveParameters : ConstitutiveParameters
    {
        double initialStrain = segment.ExperimentalStrain[0];
        double finalStrain = segment.ExperimentalStrain[^1];
        double initialTime = segment.TimePoints[0];
        double finalTime = segment.TimePoints[^1];
        double timeSpan = finalTime - initialTime;

        return new()
        {
            MechanicalModelName = MechanicalModelName,
            AcceptedStrainRange = new AcceptedRange(initialStrain, finalStrain),
            LoadResponseRelationship = LoadResponseRelationship,
            ViscoelasticEffect = ViscoelasticEffect,
            RampTimeConsideration = rampTimeConsideration,
            RampTime = rampTime,
            Strain = CreateInterpolatedParameter(segment.TimePoints, segment.ExperimentalStrain),
            Stress = new MechanicalParameter(segment.ExperimentalStress[0]),
            TimeStep = CalculateIntegrationTimeStep(segment.TimePoints, timeSpan, rampTime),
            ConstitutiveParameters = default!
        };
    }

    /// <summary>
    /// Creates a new <see cref="MechanicalModelCurveFitOutput"/> with model metadata, statistical comparison metrics (<c>R²</c>, <c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, <c>BIC</c>, <c>RSS</c>),
    /// and parameter confidence intervals.
    /// </summary>
    protected MechanicalModelCurveFitOutput CreateCurveFitOutput(
        IReadOnlyList<CurveSegment> segments,
        ConstitutiveParameters constitutiveParameters,
        AcceptedRange acceptedRange,
        RampTimeConsideration rampTimeConsideration,
        double rSquared,
        double rss,
        int iterations,
        IReadOnlyList<MechanicalModelParameterConfidenceInterval> confidenceIntervals,
        int? sampleCountOverride = null)
    {
        int sampleCount = sampleCountOverride ?? segments.Sum(static s => s.TimePoints.Length);
        int parameterCount = confidenceIntervals.Count;
        GoodnessOfFitMetrics metrics = goodnessOfFitCalculator.CalculateFromRSquared(rss, rSquared, sampleCount, parameterCount);

        return new(
            segments,
            confidenceIntervals,
            constitutiveParameters,
            metrics,
            acceptedRange,
            LoadResponseRelationship,
            ViscoelasticEffect,
            rampTimeConsideration,
            rSquared,
            iterations);
    }

    /// <summary>
    /// Combines chronologically ordered experimental segments into a single zero-based trajectory while deduplicating touching boundary timestamps.
    /// </summary>
    /// <param name="segments">Chronologically ordered segments.</param>
    /// <returns>The unified <see cref="CurveSegment"/> and optional loading ramp duration when starting with <see cref="SegmentType.Ramp"/>.</returns>
    protected static (CurveSegment CombinedSegment, double? RampTime) CombineSegments(IReadOnlyList<CurveSegment> segments)
    {
        double origin = segments[0].TimePoints[0];
        double? rampTime = null;
        if (segments[0].Type is SegmentType.Ramp)
        {
            double rampEnd = segments.Count > 1 ? segments[1].TimePoints[0] : segments[0].TimePoints[^1];
            rampTime = Math.Max(0.0, rampEnd - origin);
        }

        int totalCount = segments[0].TimePoints.Length;
        double lastRawTime = segments[0].TimePoints[^1];
        int[] startIndices = new int[segments.Count];

        for (int s = 1; s < segments.Count; s++)
        {
            double[] times = segments[s].TimePoints;
            int startIndex = times.Length > 1 && times[0] <= lastRawTime ? 1 : 0;
            startIndices[s] = startIndex;
            totalCount += times.Length - startIndex;
            lastRawTime = times[^1];
        }

        double[] combinedTimes = new double[totalCount];
        double[] combinedStrains = new double[totalCount];
        double[] combinedStresses = new double[totalCount];

        int offset = 0;
        for (int s = 0; s < segments.Count; s++)
        {
            CurveSegment segment = segments[s];
            int startIndex = startIndices[s];
            for (int i = startIndex; i < segment.TimePoints.Length; i++)
            {
                combinedTimes[offset] = segment.TimePoints[i] - origin;
                combinedStrains[offset] = segment.ExperimentalStrain[i];
                combinedStresses[offset] = segment.ExperimentalStress[i];
                offset++;
            }
        }

        CurveSegment combined = new()
        {
            Type = segments[0].Type,
            TimePoints = combinedTimes,
            ExperimentalStrain = combinedStrains,
            ExperimentalStress = combinedStresses
        };

        return (combined, rampTime);
    }

    /// <summary>
    /// Excludes non-positive timestamps (<c>t &lt;= Tolerance</c>) from a segment for power-law kernel evaluation under <see cref="RampTimeConsideration.Disregard"/>.
    /// </summary>
    /// <param name="segment">The input curve segment.</param>
    /// <returns>A segment containing only points with <c>TimePoints[i] &gt; MathematicConstants.Tolerance</c>.</returns>
    protected static CurveSegment FilterPositiveTimePoints(CurveSegment segment)
    {
        int positiveCount = 0;
        for (int i = 0; i < segment.TimePoints.Length; i++)
        {
            if (segment.TimePoints[i] > MathematicConstants.Tolerance)
                positiveCount++;
        }

        if (positiveCount == segment.TimePoints.Length)
            return segment;

        double[] positiveTimes = new double[positiveCount];
        double[] positiveStrains = new double[positiveCount];
        double[] positiveStresses = new double[positiveCount];

        int writeIndex = 0;
        for (int i = 0; i < segment.TimePoints.Length; i++)
        {
            if (segment.TimePoints[i] <= MathematicConstants.Tolerance)
                continue;

            positiveTimes[writeIndex] = segment.TimePoints[i];
            positiveStrains[writeIndex] = segment.ExperimentalStrain[i];
            positiveStresses[writeIndex] = segment.ExperimentalStress[i];
            writeIndex++;
        }

        return segment with
        {
            TimePoints = positiveTimes,
            ExperimentalStrain = positiveStrains,
            ExperimentalStress = positiveStresses
        };
    }

    /// <summary>
    /// Estimates an initial secant modulus across a loading segment clamped within physical bounds.
    /// </summary>
    /// <param name="ramp">The loading segment.</param>
    /// <param name="minValue">Lower clamp bound.</param>
    /// <param name="maxValue">Upper clamp bound.</param>
    /// <returns>Estimated initial tangent/secant modulus.</returns>
    protected static double EstimateInitialTangentModulus(CurveSegment ramp, double minValue = 1e-3, double maxValue = 1e5)
    {
        double deltaStrain = Math.Max(ramp.ExperimentalStrain[^1] - ramp.ExperimentalStrain[0], 1e-6);
        double deltaStress = ramp.ExperimentalStress[^1] - ramp.ExperimentalStress[0];
        return Math.Clamp(deltaStress / deltaStrain, minValue, maxValue);
    }

    private static double CalculateIntegrationTimeStep(double[] timePoints, double timeSpan, double? rampTime)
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

        double maxStep = timeSpan / 150.0;
        if (rampTime is > 0.0)
            maxStep = Math.Min(maxStep, rampTime.Value / 4.0);

        return Math.Max(minPositiveStep, maxStep);
    }

    private static MechanicalParameter CreateInterpolatedParameter(double[] timePoints, double[] values)
    {
        double initialValue = values[0];
        double initialTime = timePoints[0];
        double finalTime = timePoints[^1];

        double activeDerivativeStart = finalTime;
        double activeDerivativeEnd = initialTime - 1.0;
        for (int i = 1; i < timePoints.Length; i++)
        {
            if (values[i] != values[i - 1])
            {
                if (timePoints[i - 1] < activeDerivativeStart)
                    activeDerivativeStart = timePoints[i - 1];

                activeDerivativeEnd = timePoints[i];
            }
        }

        GenericFunction deltaExpression = new(
            initialTime,
            finalTime,
            time => EvaluatePiecewiseLinear(timePoints, values, time) - initialValue,
            time => EvaluatePiecewiseLinearDerivative(timePoints, values, time, activeDerivativeStart, activeDerivativeEnd));

        return new MechanicalParameter(initialValue, deltaExpression);
    }

    private static double EvaluatePiecewiseLinear(double[] timePoints, double[] values, double time)
    {
        if (time <= timePoints[0])
            return values[0];

        if (time >= timePoints[^1])
            return values[^1];

        int index = Array.BinarySearch(timePoints, time);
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

    private static double EvaluatePiecewiseLinearDerivative(
        double[] timePoints,
        double[] values,
        double time,
        double activeDerivativeStart,
        double activeDerivativeEnd)
    {
        if (time < activeDerivativeStart || time > activeDerivativeEnd)
            return 0.0;

        int index = Array.BinarySearch(timePoints, time);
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
