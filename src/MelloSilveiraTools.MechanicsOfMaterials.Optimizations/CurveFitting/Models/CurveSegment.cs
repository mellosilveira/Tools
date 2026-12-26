namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;

public record CurveSegment
{
    public required SegmentType Type { get; init; }
    public required ReadOnlyMemory<double> TimePoints { get; init; }
    public required ReadOnlyMemory<double> ExperimentalStrain { get; init; }
    public required ReadOnlyMemory<double> ExperimentalStress { get; init; }
}