using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;

namespace AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps;

/// <summary>
/// Pure helpers describing the target segment cycles of the real specimen protocol.
/// </summary>
public static class RealSpecimenCycles
{
    /// <summary>
    /// Counts non-overlapping occurrences of <paramref name="pattern"/> as consecutive segment types, using the same
    /// greedy matching strategy as the curve fitter steps.
    /// </summary>
    /// <param name="segments">Chronological segments.</param>
    /// <param name="pattern">Target cycle, in chronological order.</param>
    /// <returns>The number of complete cycles.</returns>
    public static int Count(IReadOnlyList<CurveSegment> segments, IReadOnlyList<SegmentType> pattern)
    {
        int cycles = 0;
        int matched = 0;
        foreach (CurveSegment segment in segments)
        {
            if (segment.Type != pattern[matched])
            {
                matched = segment.Type == pattern[0] ? 1 : 0;
                continue;
            }

            matched++;
            if (matched != pattern.Count)
                continue;

            cycles++;
            matched = 0;
        }

        return cycles;
    }
}
