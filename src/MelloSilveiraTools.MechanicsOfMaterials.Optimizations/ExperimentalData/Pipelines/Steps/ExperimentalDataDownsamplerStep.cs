using MelloSilveiraTools.Core.Pipelines.Steps;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using System.Runtime.CompilerServices;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps;

/// <summary>
/// Pipeline step responsible for downsampling a stream of <see cref="SegmentedDataPoint"/> by skipping points that are too close in time.
/// Always preserves each segment's final point before transitioning or ending the stream.
/// </summary>
/// <param name="skipTimeStep">Minimum elapsed time between emitted points within the same segment. When <see langword="null"/>, all points are emitted.</param>
public sealed class ExperimentalDataDownsamplerStep(double? skipTimeStep) : IAsyncEnumerablePipelineStep<SegmentedDataPoint, SegmentedDataPoint>
{
    private double? _lastTime = null;
    private readonly double _skipTimeStep = skipTimeStep ?? 0;
    private SegmentType? _lastSegmentType;
    private SegmentedDataPoint? _pendingLastPoint;

    /// <inheritdoc/>
    public string Name => nameof(ExperimentalDataDownsamplerStep);

    /// <inheritdoc/>
    public async IAsyncEnumerable<SegmentedDataPoint> ExecuteAsync(SegmentedDataPoint input, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Always flush the active segment's final point and pass through the Unknown EOF sentinel.
        if (input.SegmentType == SegmentType.Unknown)
        {
            if (_pendingLastPoint is SegmentedDataPoint pending)
                yield return pending;

            yield return input;
            yield break;
        }

        if (_lastSegmentType is not null && _lastSegmentType != input.SegmentType && _pendingLastPoint is SegmentedDataPoint previousSegmentLastPoint)
        {
            yield return previousSegmentLastPoint;
            _pendingLastPoint = null;
        }

        if (_lastTime is null || _lastSegmentType != input.SegmentType || (input.ProcessedDataPoint.Time - _lastTime.Value) >= _skipTimeStep)
        {
            _lastSegmentType = input.SegmentType;
            _lastTime = input.ProcessedDataPoint.Time;
            _pendingLastPoint = null;
            yield return input;
        }
        else
        {
            _pendingLastPoint = input;
        }

        await Task.CompletedTask;
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        _lastTime = null;
        _lastSegmentType = null;
        _pendingLastPoint = null;
        return ValueTask.CompletedTask;
    }
}
