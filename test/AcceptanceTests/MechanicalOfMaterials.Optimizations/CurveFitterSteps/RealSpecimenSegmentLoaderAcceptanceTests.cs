using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;

namespace AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps;

/// <summary>
/// Guards the premise of the curve fitter acceptance suite: the real specimen must be segmented by the production
/// segmenter into repeated <c>Ramp, Relaxation, Descent, Recovery</c> cycles at increasing strain levels.
/// </summary>
/// <param name="output">xUnit diagnostic output.</param>
public sealed class RealSpecimenSegmentLoaderAcceptanceTests(ITestOutputHelper output)
{
    /// <summary>
    /// Prints the segmented protocol for diagnosis and verifies it contains full four-phase cycles.
    /// </summary>
    [Fact]
    public async Task LoadAsync_FullRealSpecimen_ShouldContainRepeatedRampRelaxationDescentRecoveryCycles()
    {
        RealSpecimenSegmentLoader loader = GlobalServiceProvider.Provider.GetRequiredService<RealSpecimenSegmentLoader>();

        CurveSegment[] segments = await loader.LoadAsync();

        for (int i = 0; i < segments.Length; i++)
        {
            CurveSegment s = segments[i];
            output.WriteLine($"{i,3} {s.Type,-10} n={s.TimePoints.Length,4} t=[{s.TimePoints.Span[0]:F3}..{s.TimePoints.Span[^1]:F3}] strain=[{s.ExperimentalStrain.Span[0]:F5}..{s.ExperimentalStrain.Span[^1]:F5}] stress=[{s.ExperimentalStress.Span[0]:F4}..{s.ExperimentalStress.Span[^1]:F4}]");
        }

        Assert.NotEmpty(segments);
        Assert.DoesNotContain(segments, static s => s.Type is SegmentType.Unknown);
        Assert.Equal(4, RealSpecimenCycles.Count(segments, [SegmentType.Ramp, SegmentType.Relaxation]));
        Assert.Equal(3, RealSpecimenCycles.Count(segments, [SegmentType.Ramp, SegmentType.Relaxation, SegmentType.Descent, SegmentType.Recovery]));
    }
}
