using MelloSilveiraTools.Core.Files.Providers;
using MelloSilveiraTools.Mathematics.NumericalMethods.Differentiations;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps;
using Microsoft.Extensions.Logging.Abstractions;

namespace AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps;

/// <summary>
/// Produces the chronological <see cref="CurveSegment"/> stream of the full real specimen
/// <c>LCA_02_07_21_L38_D11</c> (anterior cruciate ligament, multi-strain stress-relaxation protocol) by running the
/// production <see cref="ExperimentalDataSegmenterStep"/> and <see cref="CurveCycleBuilderStep"/> over the raw CSV pair,
/// exactly as <c>ExperimentalDataProcessingPipeline</c> does before the curve fitter step.
/// </summary>
/// <remarks>
/// The preconditioning cycles (strain 0 to 0.02) recorded before <see cref="StartExperimentalTimeThreshold"/> are discarded.
/// Each emitted segment is thinned with a time-proportional rule (dense at the segment start, sparse afterwards), because the
/// raw 0.1 s sampling of 400 s plateaus would make the hereditary-integral fits impractically slow for an acceptance suite.
/// </remarks>
/// <param name="differentiation">Numerical differentiation used by the segmenter step.</param>
/// <param name="fileStorageService">Storage service used to open the raw CSV files.</param>
public sealed class RealSpecimenSegmentLoader(
    IDifferentiation differentiation,
    IFileStorageService fileStorageService)
{
    /// <summary>
    /// Experimental time (s) below which the preconditioning transient is discarded.
    /// </summary>
    public const double StartExperimentalTimeThreshold = 1202.0;

    private const double MinimumTimeStep = 0.1;
    private const double RelativeTimeStep = 0.05;

    private readonly Lock _cacheLock = new();
    private Task<CurveSegment[]>? _cachedLoadTask;

    /// <summary>
    /// Loads and segments the full real specimen once per test-runner process and returns the cached segments on subsequent calls.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Chronologically ordered segments, without any end-of-stream marker (as emitted by the production pipeline).</returns>
    public Task<CurveSegment[]> LoadAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Task<CurveSegment[]> loadTask;
        lock (_cacheLock)
        {
            bool needsLoad = _cachedLoadTask is null || _cachedLoadTask.IsFaulted || _cachedLoadTask.IsCanceled;
            if (needsLoad)
                _cachedLoadTask = LoadInternalAsync();

            loadTask = _cachedLoadTask!;
        }

        return loadTask.WaitAsync(cancellationToken);
    }

    private async Task<CurveSegment[]> LoadInternalAsync()
    {
        string directory = Path.Combine(AppContext.BaseDirectory, "MechanicalOfMaterials.Optimizations", "CurveFitterSteps", "TestData", "SoftTissueFull");
        ExperimentalDataSegmenterInput input = new(
            StartExperimentalTimeThreshold,
            Path.Combine(directory, "LCA_02_07_21_L38_D11_strain.csv"),
            Path.Combine(directory, "LCA_02_07_21_L38_D11_stress.csv"),
            new ExperimentalDataProcessingOptions(BufferSize: 10, AccelerationTolerance: 2.0));

        await using ExperimentalDataSegmenterStep segmenterStep = new(NullLogger<ExperimentalDataSegmenterStep>.Instance, differentiation, fileStorageService);
        await using CurveCycleBuilderStep builderStep = new();

        List<CurveSegment> segments = [];
        await foreach (SegmentedDataPoint point in segmenterStep.ExecuteAsync(input, CancellationToken.None).ConfigureAwait(false))
        {
            await foreach (CurveCycle cycle in builderStep.ExecuteAsync(point, CancellationToken.None).ConfigureAwait(false))
            {
                double origin = cycle.OriginTime;
                foreach (CurveSegment segment in cycle.Segments)
                    segments.Add(Thin(segment, origin));
            }
        }

        return [.. segments];
    }

    private static CurveSegment Thin(CurveSegment segment, double origin)
    {
        ReadOnlySpan<double> sourceTimes = segment.TimePoints.Span;
        ReadOnlySpan<double> sourceStrains = segment.ExperimentalStrain.Span;
        ReadOnlySpan<double> sourceStresses = segment.ExperimentalStress.Span;
        int lastIndex = sourceTimes.Length - 1;
        List<int> kept = [0];
        double lastKeptTime = sourceTimes[0];
        for (int i = 1; i < lastIndex; i++)
        {
            double elapsed = sourceTimes[i] - sourceTimes[0];
            double requiredStep = Math.Max(MinimumTimeStep, RelativeTimeStep * elapsed);
            if (sourceTimes[i] - lastKeptTime < requiredStep)
                continue;

            kept.Add(i);
            lastKeptTime = sourceTimes[i];
        }

        if (lastIndex > 0)
            kept.Add(lastIndex);

        int count = kept.Count;
        double[] times = new double[count];
        double[] strains = new double[count];
        double[] stresses = new double[count];
        for (int i = 0; i < count; i++)
        {
            int idx = kept[i];
            times[i] = sourceTimes[idx] + origin;
            strains[i] = sourceStrains[idx];
            stresses[i] = sourceStresses[idx];
        }

        return segment with
        {
            TimePoints = times,
            ExperimentalStrain = strains,
            ExperimentalStress = stresses
        };
    }
}
