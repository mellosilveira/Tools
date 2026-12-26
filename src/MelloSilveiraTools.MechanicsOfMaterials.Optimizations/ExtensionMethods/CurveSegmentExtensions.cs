using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExtensionMethods;

/// <summary>
/// Provides extension methods for collections of <see cref="CurveSegment"/>.
/// </summary>
public static class CurveSegmentExtensions
{
    extension(IReadOnlyList<CurveSegment> curveSegments)
    {
        /// <summary>
        /// Calculates the average time step (Δt) directly across all curve segments in the collection.
        /// Utilizes the telescoping property of consecutive intervals for O(N_segments) complexity and zero heap allocations.
        /// </summary>
        /// <returns>The average interval between consecutive time points across all segments, or 0.0 if no intervals exist.</returns>
        public double CalculateAverageTimeStep()
        {
            double sum = 0.0;
            int count = 0;

            for (int i = 0; i < curveSegments.Count; i++)
            {
                ReadOnlySpan<double> timePoints = curveSegments[i].TimePoints.Span;
                if (timePoints.Length > 1)
                {
                    sum += timePoints[^1] - timePoints[0];
                    count += timePoints.Length - 1;
                }
            }

            return count > 0 ? sum / count : 0.0;
        }

        /// <summary>
        /// Combines all curve segments into a single zero-based <see cref="CurveSegment"/> covering the full trajectory.
        /// </summary>
        /// <returns>A combined <see cref="CurveSegment"/> with <see cref="SegmentType.All"/> and origin-shifted time points.</returns>
        public CurveSegment Combine()
        {
            double origin = curveSegments[0].TimePoints.Span[0];

            int totalCount = curveSegments.TotalCount();
            double[] combinedTimes = new double[totalCount];
            double[] combinedStrains = new double[totalCount];
            double[] combinedStresses = new double[totalCount];

            int offset = 0;
            for (int s = 0; s < curveSegments.Count; s++)
            {
                CurveSegment segment = curveSegments[s];
                ReadOnlySpan<double> times = segment.TimePoints.Span;
                int count = times.Length;

                if (origin == 0.0)
                {
                    times.CopyTo(combinedTimes.AsSpan(offset));
                }
                else
                {
                    for (int i = 0; i < count; i++)
                        combinedTimes[offset + i] = times[i] - origin;
                }

                segment.ExperimentalStrain.Span.CopyTo(combinedStrains.AsSpan(offset));
                segment.ExperimentalStress.Span.CopyTo(combinedStresses.AsSpan(offset));

                offset += count;
            }

            return new()
            {
                Type = SegmentType.All,
                TimePoints = combinedTimes,
                ExperimentalStrain = combinedStrains,
                ExperimentalStress = combinedStresses
            };
        }

        /// <summary>
        /// Combines the curve segments matching any of the specified <paramref name="segmentTypes"/> into a single zero-based <see cref="CurveSegment"/>.
        /// </summary>
        /// <param name="segmentTypes">Segment types to include in the combined trajectory.</param>
        /// <returns>A combined <see cref="CurveSegment"/> with <see cref="SegmentType.All"/> and origin-shifted time points.</returns>
        public CurveSegment Combine(params ReadOnlySpan<SegmentType> segmentTypes)
        {
            int totalCount = 0;
            double origin = 0.0;
            bool hasOrigin = false;

            for (int i = 0; i < curveSegments.Count; i++)
            {
                CurveSegment segment = curveSegments[i];
                if (!segmentTypes.Contains(segment.Type))
                    continue;

                if (!hasOrigin)
                {
                    origin = segment.TimePoints.Span[0];
                    hasOrigin = true;
                }

                totalCount += segment.TimePoints.Length;
            }

            if (!hasOrigin)
                throw new InvalidOperationException("No curve segments matched the requested segment types.");

            double[] combinedTimes = new double[totalCount];
            double[] combinedStrains = new double[totalCount];
            double[] combinedStresses = new double[totalCount];

            int offset = 0;
            for (int i = 0; i < curveSegments.Count; i++)
            {
                CurveSegment segment = curveSegments[i];
                if (!segmentTypes.Contains(segment.Type))
                    continue;

                ReadOnlySpan<double> times = segment.TimePoints.Span;
                int count = times.Length;
                if (origin == 0.0)
                    times.CopyTo(combinedTimes.AsSpan(offset));
                else
                {
                    for (int j = 0; j < count; j++)
                        combinedTimes[offset + j] = times[j] - origin;
                }

                segment.ExperimentalStrain.Span.CopyTo(combinedStrains.AsSpan(offset));
                segment.ExperimentalStress.Span.CopyTo(combinedStresses.AsSpan(offset));
                offset += count;
            }

            return new()
            {
                Type = SegmentType.All,
                TimePoints = combinedTimes,
                ExperimentalStrain = combinedStrains,
                ExperimentalStress = combinedStresses
            };
        }

        /// <summary>
        /// Extracts the array of time point memories from all curve segments without LINQ allocations.
        /// </summary>
        /// <returns>An array where each element is the time points memory of the corresponding curve segment.</returns>
        public ReadOnlyMemory<double>[] GetTimePoints()
        {
            ReadOnlyMemory<double>[] timePointsArrays = new ReadOnlyMemory<double>[curveSegments.Count];
            for (int i = 0; i < curveSegments.Count; i++)
                timePointsArrays[i] = curveSegments[i].TimePoints;

            return timePointsArrays;
        }

        /// <summary>
        /// Retrieves the elapsed time duration (Δt) of the first ramp segment found in the collection.
        /// </summary>
        /// <returns>The duration of the first ramp segment.</returns>
        /// <exception cref="InvalidOperationException">Thrown when no <see cref="SegmentType.Ramp"/> segment exists in the collection.</exception>
        public double GetFirstRampTime()
        {
            for (int i = 0; i < curveSegments.Count; i++)
            {
                CurveSegment segment = curveSegments[i];
                if (segment.Type == SegmentType.Ramp)
                    return segment.GetRampTime();
            }

            throw new InvalidOperationException($"No '{SegmentType.Ramp}' segment was found in the collection.");
        }

        /// <summary>
        /// Calculates the total count of time points across all curve segments in the collection.
        /// </summary>
        /// <returns>The total count of time points.</returns>
        public int TotalCount()
        {
            int totalCount = curveSegments[0].TimePoints.Length;
            for (int s = 1; s < curveSegments.Count; s++)
            {
                totalCount += curveSegments[s].TimePoints.Length;
            }

            return totalCount;
        }
    }

    extension(CurveSegment curveSegment)
    {
        /// <summary>
        /// Calculates the total elapsed time span (Δt = t_final − t_initial) covered by the segment.
        /// </summary>
        /// <returns>The difference between the final and initial timestamps of the segment.</returns>
        public double GetTimeSpan() => curveSegment.TimePoints.Span[^1] - curveSegment.TimePoints.Span[0];

        /// <summary>
        /// Retrieves the elapsed time duration (Δt) of a ramp curve segment.
        /// </summary>
        /// <returns>The duration of the ramp segment.</returns>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="CurveSegment.Type"/> is not <see cref="SegmentType.Ramp"/>.</exception>
        public double GetRampTime() => curveSegment.Type == SegmentType.Ramp
            ? curveSegment.GetTimeSpan()
            : throw new InvalidOperationException($"Expected segment type '{SegmentType.Ramp}', but got '{curveSegment.Type}'.");

        /// <summary>
        /// Computes the minimum and maximum experimental strain observed across the segment as an <see cref="AcceptedRange"/>.
        /// </summary>
        /// <returns>An <see cref="AcceptedRange"/> spanning from the minimum to the maximum experimental strain in the segment.</returns>
        public AcceptedRange GetAcceptedStrainRange()
        {
            ReadOnlySpan<double> strains = curveSegment.ExperimentalStrain.Span;
            double minStrain = strains[0];
            double maxStrain = strains[0];
            for (int i = 1; i < strains.Length; i++)
            {
                double strain = strains[i];
                if (strain < minStrain)
                    minStrain = strain;

                if (strain > maxStrain)
                    maxStrain = strain;
            }

            return new AcceptedRange(minStrain, maxStrain);
        }

        /// <summary>
        /// Returns a copy of the segment with <paramref name="offset"/> added to every timestamp, or the same instance when <paramref name="offset"/> is <c>0.0</c>.
        /// </summary>
        /// <param name="offset">Time shift applied to each point (use negative values to shift toward zero).</param>
        /// <returns>A segment with shifted timestamps.</returns>
        public CurveSegment ShiftTimePoints(double offset)
        {
            if (offset == 0.0)
                return curveSegment;

            ReadOnlySpan<double> source = curveSegment.TimePoints.Span;
            double[] shifted = new double[source.Length];
            for (int i = 0; i < source.Length; i++)
                shifted[i] = source[i] + offset;

            return curveSegment with { TimePoints = shifted };
        }
    }
}
