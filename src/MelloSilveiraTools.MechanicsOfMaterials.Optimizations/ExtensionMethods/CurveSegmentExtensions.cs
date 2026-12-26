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
                double[] timePoints = curveSegments[i].TimePoints;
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
            double origin = curveSegments[0].TimePoints[0];

            int totalCount = curveSegments.TotalCount();
            double[] combinedTimes = new double[totalCount];
            double[] combinedStrains = new double[totalCount];
            double[] combinedStresses = new double[totalCount];

            int offset = 0;
            foreach (CurveSegment segment in curveSegments)
            {
                double[] times = segment.TimePoints;
                int count = times.Length;

                for (int i = 0; i < count; i++)
                    combinedTimes[offset + i] = times[i] - origin;

                segment.ExperimentalStrain.AsSpan(0, count).CopyTo(combinedStrains.AsSpan(offset));
                segment.ExperimentalStress.AsSpan(0, count).CopyTo(combinedStresses.AsSpan(offset));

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
            List<CurveSegment> selected = [];
            for (int i = 0; i < curveSegments.Count; i++)
            {
                CurveSegment segment = curveSegments[i];
                if (segmentTypes.Contains(segment.Type))
                    selected.Add(segment);
            }

            return selected.Combine();
        }

        /// <summary>
        /// Extracts the jagged array of time points from all curve segments without LINQ allocations.
        /// </summary>
        /// <returns>A jagged array where each element is the time points array of the corresponding curve segment.</returns>
        public double[][] GetTimePoints()
        {
            double[][] timePointsArrays = new double[curveSegments.Count][];
            for (int i = 0; i < curveSegments.Count; i++)
            {
                timePointsArrays[i] = curveSegments[i].TimePoints;
            }
            return timePointsArrays;
        }

        /// <summary>
        /// Retrieves the elapsed time duration (Δt) of the first ramp segment found in the collection.
        /// </summary>
        /// <returns>The duration of the first ramp segment.</returns>
        /// <exception cref="InvalidOperationException">Thrown when no <see cref="SegmentType.Ramp"/> segment exists in the collection.</exception>
        public double GetFirstRampTime() => curveSegments.First(static cs => cs.Type == SegmentType.Ramp).GetRampTime();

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
        /// Retrieves the elapsed time duration (Δt) of a ramp curve segment.
        /// </summary>
        /// <returns>The duration of the ramp segment.</returns>
        /// <exception cref="InvalidOperationException">Thrown when <see cref="CurveSegment.Type"/> is not <see cref="SegmentType.Ramp"/>.</exception>
        public double GetRampTime() => curveSegment.Type == SegmentType.Ramp
            ? curveSegment.TimePoints[^1] - curveSegment.TimePoints[0]
            : throw new InvalidOperationException($"Expected segment type '{SegmentType.Ramp}', but got '{curveSegment.Type}'.");
    }
}
