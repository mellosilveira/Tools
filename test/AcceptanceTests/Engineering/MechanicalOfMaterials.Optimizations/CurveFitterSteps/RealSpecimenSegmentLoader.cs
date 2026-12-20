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
/// production <see cref="ExperimentalDataSegmenterStep"/> and <see cref="CurveSegmentBuilderStep"/> over the raw CSV pair,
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
        string directory = Path.Combine(AppContext.BaseDirectory, "Engineering", "MechanicalOfMaterials.Optimizations", "CurveFitterSteps", "TestData", "SoftTissueFull");
        ExperimentalDataSegmenterInput input = new(
            StartExperimentalTimeThreshold,
            Path.Combine(directory, "LCA_02_07_21_L38_D11_strain.csv"),
            Path.Combine(directory, "LCA_02_07_21_L38_D11_stress.csv"),
            new ExperimentalDataProcessingOptions(BufferSize: 10, AccelerationTolerance: 2.0));

        ExperimentalDataSegmenterStep segmenterStep = new(NullLogger<ExperimentalDataSegmenterStep>.Instance, differentiation, fileStorageService);
        CurveSegmentBuilderStep builderStep = new();

        List<CurveSegment> segments = [];
        await foreach (SegmentedDataPoint point in segmenterStep.ExecuteAsync(input, CancellationToken.None).ConfigureAwait(false))
        {
            await foreach (CurveSegment segment in builderStep.ExecuteAsync(point, CancellationToken.None).ConfigureAwait(false))
                segments.Add(Thin(segment));
        }

        return [.. segments];
    }

    private static CurveSegment Thin(CurveSegment segment)
    {
        int lastIndex = segment.TimePoints.Length - 1;
        List<int> kept = [0];
        double lastKeptTime = segment.TimePoints[0];
        for (int i = 1; i < lastIndex; i++)
        {
            double elapsed = segment.TimePoints[i] - segment.TimePoints[0];
            double requiredStep = Math.Max(MinimumTimeStep, RelativeTimeStep * elapsed);
            if (segment.TimePoints[i] - lastKeptTime < requiredStep)
                continue;

            kept.Add(i);
            lastKeptTime = segment.TimePoints[i];
        }

        if (lastIndex > 0)
            kept.Add(lastIndex);

        return segment with
        {
            TimePoints = [.. kept.Select(i => segment.TimePoints[i])],
            ExperimentalStrain = [.. kept.Select(i => segment.ExperimentalStrain[i])],
            ExperimentalStress = [.. kept.Select(i => segment.ExperimentalStress[i])]
        };
    }
}
