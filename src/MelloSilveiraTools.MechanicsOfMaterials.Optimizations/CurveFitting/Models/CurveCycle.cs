using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExtensionMethods;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;

/// <summary>
/// Represents a single mechanical loading cycle containing at least <see cref="SegmentType.Ramp"/> and
/// <see cref="SegmentType.Relaxation"/>, normalized so its first segment starts at <c>t = 0</c> while
/// preserving the original start timestamp in <see cref="OriginTime"/>.
/// </summary>
public sealed record CurveCycle
{
    private CurveCycle(
        CurveSegment ramp,
        CurveSegment relaxation,
        CurveSegment? descent,
        CurveSegment? recovery,
        CurveSegment[] segments,
        CurveSegment combined,
        double originTime,
        double rampTime,
        double minStrain,
        double peakStrain)
    {
        Ramp = ramp;
        Relaxation = relaxation;
        Descent = descent;
        Recovery = recovery;
        Segments = segments;
        Combined = combined;
        OriginTime = originTime;
        RampTime = rampTime;
        MinStrain = minStrain;
        PeakStrain = peakStrain;
    }

    /// <summary>Gets the mandatory ramp loading segment, normalized to <see cref="OriginTime"/>.</summary>
    public CurveSegment Ramp { get; }

    /// <summary>Gets the mandatory stress-relaxation hold segment, normalized to <see cref="OriginTime"/>.</summary>
    public CurveSegment Relaxation { get; }

    /// <summary>Gets the optional unloading descent segment, normalized to <see cref="OriginTime"/>.</summary>
    public CurveSegment? Descent { get; }

    /// <summary>Gets the optional recovery segment, normalized to <see cref="OriginTime"/>.</summary>
    public CurveSegment? Recovery { get; }

    /// <summary>Gets all present segments in chronological order, normalized to <see cref="OriginTime"/>.</summary>
    public CurveSegment[] Segments { get; }

    /// <summary>Gets all present segments concatenated into a single <see cref="SegmentType.All"/> segment starting at <c>t = 0</c>.</summary>
    public CurveSegment Combined { get; }

    /// <summary>Gets the original timestamp (<c>t₀</c>) of the cycle's first point before normalization.</summary>
    public double OriginTime { get; }

    /// <summary>Gets the elapsed duration of <see cref="Ramp"/>, precomputed during <see cref="Create(IReadOnlyList{CurveSegment}, double)"/>.</summary>
    public double RampTime { get; }

    /// <summary>Gets the minimum experimental strain across <see cref="Combined"/>.</summary>
    public double MinStrain { get; }

    /// <summary>Gets the maximum experimental strain across <see cref="Combined"/>.</summary>
    public double PeakStrain { get; }

    /// <summary>
    /// Creates a normalized <see cref="CurveCycle"/> from an ordered collection of raw segments belonging to one cycle.
    /// Allocates a single contiguous buffer backing <see cref="Combined"/>, shifts timestamps by <c>-rawSegments[0].TimePoints.Span[0]</c>,
    /// and exposes each phase in <see cref="Segments"/> as a zero-copy <see cref="ReadOnlyMemory{T}"/> slice.
    /// </summary>
    /// <param name="rawSegments">Ordered segments belonging to a single cycle containing <see cref="SegmentType.Ramp"/> and <see cref="SegmentType.Relaxation"/>.</param>
    /// <returns>A normalized zero-duplication <see cref="CurveCycle"/>.</returns>
    public static CurveCycle Create(IReadOnlyList<CurveSegment> rawSegments) => Create(rawSegments, baseOriginTime: 0.0);

    /// <summary>
    /// Returns a <see cref="CurveCycle"/> retaining only the segments matching <paramref name="targetSegments"/>
    /// (with <see cref="OriginTime"/> adjusted so <c>Time + OriginTime</c> always recovers the original timestamp).
    /// Returns <see langword="null"/> if any requested segment type is absent from this cycle.
    /// </summary>
    /// <param name="targetSegments">Segment types required in the filtered cycle.</param>
    /// <returns>A matching filtered <see cref="CurveCycle"/>, or <see langword="null"/> when incomplete.</returns>
    public CurveCycle? Filter(IReadOnlyList<SegmentType> targetSegments)
    {
        List<CurveSegment> matched = [];
        for (int i = 0; i < Segments.Length; i++)
        {
            if (targetSegments.Contains(Segments[i].Type))
                matched.Add(Segments[i]);
        }

        if (matched.Count == 0)
            return null;

        return matched.Count == Segments.Length ? this : Create(matched, OriginTime);
    }

    private static CurveCycle Create(IReadOnlyList<CurveSegment> rawSegments, double baseOriginTime)
    {
        double timeShiftOrigin = rawSegments[0].TimePoints.Span[0];
        double originTime = baseOriginTime + timeShiftOrigin;
        int totalCount = rawSegments.TotalCount();
        double[] combinedTimes = new double[totalCount];
        double[] combinedStrains = new double[totalCount];
        double[] combinedStresses = new double[totalCount];

        // ReadOnlyMemory<double> stores only a view (reference + offset + length) over the backing double[], without copying data.
        // Populating combinedTimes/Strains/Stresses below fills the shared memory directly, so Combined and every sliced segment reflect the same values (1x memory).
        ReadOnlyMemory<double> timesMemory = combinedTimes;
        ReadOnlyMemory<double> strainsMemory = combinedStrains;
        ReadOnlyMemory<double> stressesMemory = combinedStresses;

        CurveSegment[] slicedSegments = new CurveSegment[rawSegments.Count];
        CurveSegment? ramp = null;
        CurveSegment? relaxation = null;
        CurveSegment? descent = null;
        CurveSegment? recovery = null;
        int offset = 0;

        for (int i = 0; i < rawSegments.Count; i++)
        {
            CurveSegment raw = rawSegments[i];
            ReadOnlySpan<double> srcTimes = raw.TimePoints.Span;
            int count = srcTimes.Length;

            if (timeShiftOrigin == 0.0)
            {
                srcTimes.CopyTo(combinedTimes.AsSpan(offset));
            }
            else
            {
                for (int j = 0; j < count; j++)
                    combinedTimes[offset + j] = srcTimes[j] - timeShiftOrigin;
            }

            raw.ExperimentalStrain.Span.CopyTo(combinedStrains.AsSpan(offset));
            raw.ExperimentalStress.Span.CopyTo(combinedStresses.AsSpan(offset));

            CurveSegment slice = new()
            {
                Type = raw.Type,
                TimePoints = timesMemory.Slice(offset, count),
                ExperimentalStrain = strainsMemory.Slice(offset, count),
                ExperimentalStress = stressesMemory.Slice(offset, count)
            };

            slicedSegments[i] = slice;
            switch (slice.Type)
            {
                case SegmentType.Ramp:
                    ramp ??= slice;
                    break;
                case SegmentType.Relaxation:
                    relaxation ??= slice;
                    break;
                case SegmentType.Descent:
                    descent ??= slice;
                    break;
                case SegmentType.Recovery:
                    recovery ??= slice;
                    break;
            }

            offset += count;
        }

        CurveSegment combined = new()
        {
            Type = SegmentType.All,
            TimePoints = timesMemory,
            ExperimentalStrain = strainsMemory,
            ExperimentalStress = stressesMemory
        };

        double rampTime = ramp!.GetRampTime();
        double minStrain = combinedStrains[0];
        double peakStrain = combinedStrains[0];
        for (int i = 1; i < combinedStrains.Length; i++)
        {
            double strain = combinedStrains[i];
            if (strain < minStrain)
                minStrain = strain;

            if (strain > peakStrain)
                peakStrain = strain;
        }

        return new CurveCycle(ramp!, relaxation!, descent, recovery, slicedSegments, combined, originTime, rampTime, minStrain, peakStrain);
    }
}
