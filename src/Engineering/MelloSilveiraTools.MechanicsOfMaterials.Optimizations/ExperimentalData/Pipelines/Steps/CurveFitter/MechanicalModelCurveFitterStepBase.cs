using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExtensionMethods;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Abstract base class for curve fitting pipeline steps targeting mechanical constitutive models.
/// Implements <see cref="IMechanicalModelCurveFitterStep"/> and centralizes segment combination,
/// constitutive input interpolation, and output metric construction.
/// </summary>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetRSquared">Mandatory target coefficient of determination (R²) specified by the user.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
public abstract class MechanicalModelCurveFitterStepBase(
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    double targetRSquared,
    double confidenceLevel = 0.95) : IMechanicalModelCurveFitterStep
{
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

    /// <inheritdoc />
    public abstract IAsyncEnumerable<MechanicalModelCurveFitOutput> ExecuteAsync(CurveSegment[] segments, CancellationToken cancellationToken = default);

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
        double initialStrain = segment.ExperimentalStrain.Min();
        double finalStrain = segment.ExperimentalStrain.Max();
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
            ConstitutiveParameters = default!,
        };
    }

    /// <summary>
    /// Creates a new <see cref="MechanicalModelCurveFitOutput"/> with model metadata, statistical comparison metrics (<c>R²</c>, <c>Adjusted R²</c>, <c>RMSE</c>, <c>AIC</c>, <c>BIC</c>, <c>RSS</c>),
    /// and parameter confidence intervals.
    /// </summary>
    /// <param name="segments">Experimental segments covered by the fitted output.</param>
    /// <param name="confidenceIntervals">Labeled parameter confidence intervals.</param>
    /// <param name="constitutiveParameters">Fitted constitutive parameter object.</param>
    /// <param name="acceptedRange">Valid strain operating range.</param>
    /// <param name="rampTimeConsideration">Ramp-time integration strategy applied during fitting.</param>
    /// <param name="rSquared">Coefficient of determination (<c>R²</c>).</param>
    /// <param name="rss">Residual sum of squares.</param>
    /// <param name="iterations">Total optimizer iterations performed.</param>
    /// <returns>A fully populated <see cref="MechanicalModelCurveFitOutput"/>.</returns>
    protected MechanicalModelCurveFitOutput CreateCurveFitOutput(
        IReadOnlyList<CurveSegment> segments,
        IReadOnlyList<MechanicalModelParameterConfidenceInterval> confidenceIntervals,
        ConstitutiveParameters constitutiveParameters,
        AcceptedRange acceptedRange,
        RampTimeConsideration rampTimeConsideration,
        double rSquared,
        double rss,
        int iterations)
    {
        int sampleCount = segments.Sum(static s => s.TimePoints.Length);
        int parameterCount = confidenceIntervals.Count;
        GoodnessOfFitMetrics metrics = GoodnessOfFitCalculator.CalculateFromRSquared(rss, rSquared, sampleCount, parameterCount);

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

    internal static bool TryAdvanceCycle(CurveSegment segment, IReadOnlyList<SegmentType> targetSegments, List<CurveSegment> currentCycle, [NotNullWhen(true)] out CurveSegment[]? completedCycle)
    {
        completedCycle = null;
        if (targetSegments.Count == 0 || segment.Type is SegmentType.Unknown)
        {
            currentCycle.Clear();
            return false;
        }

        if (segment.Type != targetSegments[currentCycle.Count])
        {
            currentCycle.Clear();
            if (segment.Type != targetSegments[0])
                return false;
        }

        currentCycle.Add(segment);
        if (currentCycle.Count != targetSegments.Count)
            return false;

        completedCycle = [.. currentCycle];
        currentCycle.Clear();
        return true;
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

        double targetStep = Math.Max(minPositiveStep, timeSpan / 150.0);
        if (rampTime is > 0.0)
            targetStep = Math.Min(targetStep, rampTime.Value / 4.0);

        return targetStep;
    }

    private static MechanicalParameter CreateInterpolatedParameter(double[] timePoints, double[] values)
    {
        double initialValue = values[0];

        bool hasActiveDerivative = false;
        double activeDerivativeStart = 0.0;
        double activeDerivativeEnd = 0.0;
        for (int i = 1; i < timePoints.Length; i++)
        {
            if (values[i] == values[i - 1])
                continue;

            if (!hasActiveDerivative)
            {
                activeDerivativeStart = timePoints[i - 1];
                hasActiveDerivative = true;
            }

            activeDerivativeEnd = timePoints[i];
        }

        GenericFunction deltaExpression = new(
            null,
            null,
            time =>
            {
                double interpolatedValue = EvaluatePiecewiseLinear(timePoints, values, time);
                return interpolatedValue - initialValue;
            },
            time => EvaluatePiecewiseLinearDerivative(timePoints, values, time, hasActiveDerivative, activeDerivativeStart, activeDerivativeEnd));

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
        bool hasActiveDerivative,
        double activeDerivativeStart,
        double activeDerivativeEnd)
    {
        if (!hasActiveDerivative || time < activeDerivativeStart || time > activeDerivativeEnd)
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
