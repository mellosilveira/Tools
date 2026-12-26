using MelloSilveiraTools.Core.Pipelines.Steps;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using System.Runtime.CompilerServices;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps;

/// <summary>
/// Pipeline step that aggregates contiguous <see cref="SegmentedDataPoint"/> runs into <see cref="CurveSegment"/>s
/// and emits normalized <see cref="CurveCycle"/> instances containing at least <see cref="SegmentType.Ramp"/> and
/// <see cref="SegmentType.Relaxation"/> whenever a new cycle begins or the <see cref="SegmentType.Unknown"/> end-of-stream sentinel is received.
/// </summary>
public sealed class CurveCycleBuilderStep : IAsyncEnumerablePipelineStep<SegmentedDataPoint, CurveCycle>
{
    private SegmentType _currentType = SegmentType.Unknown;
    private readonly List<double> _timePoints = [];
    private readonly List<double> _strainPoints = [];
    private readonly List<double> _stressPoints = [];
    private readonly List<CurveSegment> _currentCycleSegments = [];

    /// <inheritdoc/>
    public string Name => nameof(CurveCycleBuilderStep);

    /// <inheritdoc/>
    public async IAsyncEnumerable<CurveCycle> ExecuteAsync(SegmentedDataPoint input, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (input.SegmentType != _currentType)
        {
            if (_timePoints.Count > 0)
            {
                CurveSegment completedSegment = new()
                {
                    Type = _currentType,
                    TimePoints = _timePoints.ToArray(),
                    ExperimentalStrain = _strainPoints.ToArray(),
                    ExperimentalStress = _stressPoints.ToArray()
                };

                _timePoints.Clear();
                _strainPoints.Clear();
                _stressPoints.Clear();

                _currentCycleSegments.Add(completedSegment);
            }

            _currentType = input.SegmentType;

            if (input.SegmentType == SegmentType.Unknown)
            {
                if (_currentCycleSegments.Count > 0)
                    yield return FlushCycle();

                yield break;
            }

            if (_currentCycleSegments.Count > 0 && StartsNewCycle(input.SegmentType, _currentCycleSegments[^1].Type))
                yield return FlushCycle();
        }

        if (input.SegmentType != SegmentType.Unknown)
        {
            _timePoints.Add(input.ProcessedDataPoint.Time);
            _strainPoints.Add(input.ProcessedDataPoint.Strain);
            _stressPoints.Add(input.ProcessedDataPoint.Stress);
        }

        await Task.CompletedTask;
    }

    /// <summary>
    /// Detects a cycle boundary when the next phase repeats or regresses in chronological order
    /// (<c>Ramp (1) → Relaxation (2) → Descent (3) → Recovery (4)</c>).
    /// </summary>
    private static bool StartsNewCycle(SegmentType nextSegment, SegmentType lastSegment) => nextSegment <= lastSegment;

    private CurveCycle FlushCycle()
    {
        CurveCycle cycle = CurveCycle.Create(_currentCycleSegments);
        _currentCycleSegments.Clear();
        return cycle;
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync()
    {
        _timePoints.Clear();
        _timePoints.TrimExcess();
        
        _strainPoints.Clear();
        _strainPoints.TrimExcess();
        
        _stressPoints.Clear();
        _stressPoints.TrimExcess();

        _currentCycleSegments.Clear();
        _currentCycleSegments.TrimExcess();
        
        return ValueTask.CompletedTask;
    }
}
