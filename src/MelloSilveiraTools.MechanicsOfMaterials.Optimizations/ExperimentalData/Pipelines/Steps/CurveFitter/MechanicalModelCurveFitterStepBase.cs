using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Abstract base class for curve fitting pipeline steps targeting mechanical constitutive models.
/// Implements <see cref="IMechanicalModelCurveFitterStep"/> and centralizes common pipeline metadata,
/// lifecycle disposal, and output creation.
/// </summary>
/// <param name="targetRSquared">
/// Mandatory target coefficient of determination (R²) specified by the user as an optimization early-exit or quality gate.
/// </param>
/// <param name="confidenceLevel">
/// Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.
/// </param>
public abstract class MechanicalModelCurveFitterStepBase(double targetRSquared, double confidenceLevel = 0.95) : IMechanicalModelCurveFitterStep
{
    /// <inheritdoc />
    public virtual string Name => GetType().Name;

    /// <summary>
    /// Gets the user-specified target coefficient of determination (R²) for optimization routines.
    /// </summary>
    public double TargetRSquared { get; } = targetRSquared;

    /// <summary>
    /// Gets the desired confidence level for parameter interval estimation (e.g. 0.95 for 95%).
    /// </summary>
    public double ConfidenceLevel { get; } = confidenceLevel;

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
    public abstract IAsyncEnumerable<MechanicalModelCurveFitOutput> ExecuteAsync(CurveSegment input, CancellationToken cancellationToken = default);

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
            TimeStep = timeSpan / segment.TimePoints.Length,
            ConstitutiveParameters = default!
        };
    }

    private static MechanicalParameter CreateInterpolatedParameter(double[] timePoints, double[] values)
    {
        double initialValue = values[0];
        double initialTime = timePoints[0];
        double finalTime = timePoints[^1];

        GenericFunction deltaExpression = new(
            initialTime,
            finalTime,
            time => EvaluatePiecewiseLinear(timePoints, values, time) - initialValue,
            time => EvaluatePiecewiseLinearDerivative(timePoints, values, time));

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

    private static double EvaluatePiecewiseLinearDerivative(double[] timePoints, double[] values, double time)
    {
        if (time < timePoints[0] || time > timePoints[^1])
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

    /// <summary>
    /// Creates a new <see cref="MechanicalModelCurveFitOutput"/> with model metadata, fitting metrics, and parameter intervals.
    /// </summary>
    protected MechanicalModelCurveFitOutput CreateCurveFitOutput(
        IReadOnlyList<CurveSegment> segments,
        ConstitutiveParameters constitutiveParameters,
        AcceptedRange acceptedRange,
        RampTimeConsideration rampTimeConsideration,
        double precision,
        double finalError,
        int iterations,
        IReadOnlyList<MechanicalModelParameterConfidenceInterval> parameters)
        => new(segments, constitutiveParameters, acceptedRange, LoadResponseRelationship, ViscoelasticEffect, rampTimeConsideration, precision, finalError, iterations, parameters);

    /// <summary>
    /// Creates a new <see cref="MechanicalModelCurveFitOutput"/> with model metadata, fitting metrics, and parameter intervals, defaulting the ramp time consideration to <see cref="RampTimeConsideration.Disregard"/>.
    /// </summary>
    protected MechanicalModelCurveFitOutput CreateCurveFitOutput(
        IReadOnlyList<CurveSegment> segments,
        ConstitutiveParameters constitutiveParameters,
        AcceptedRange acceptedRange,
        double precision,
        double finalError,
        int iterations,
        IReadOnlyList<MechanicalModelParameterConfidenceInterval> parameters)
        => CreateCurveFitOutput(segments, constitutiveParameters, acceptedRange, RampTimeConsideration.Disregard, precision, finalError, iterations, parameters);

    /// <inheritdoc />
    public virtual ValueTask DisposeAsync()
    {
        GC.SuppressFinalize(this);
        return ValueTask.CompletedTask;
    }
}
