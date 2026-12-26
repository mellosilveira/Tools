using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Factories;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;
using Microsoft.Extensions.DependencyInjection;

namespace AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps;

/// <summary>
/// Base class of the per-model acceptance tests that fit a <see cref="IMechanicalModelCurveFitterStep"/> against the full
/// real specimen <c>LCA_02_07_21_L38_D11</c> for the <c>Ramp+Relaxation</c> and <c>Ramp+Relaxation+Descent+Recovery</c> scenarios.
/// Validates returned <c>ConstitutiveParameters</c> by forward stress simulation from experimental time and strain,
/// exports pointwise absolute/percentage error CSVs plus a scenario summary CSV, and audits reported statistical metrics.
/// </summary>
public abstract class RealSpecimenCurveFitterStepAcceptanceTestsBase
{
    private static readonly SegmentType[] RampAndRelaxation = [SegmentType.Ramp, SegmentType.Relaxation];
    private static readonly SegmentType[] RampRelaxationDescentAndRecovery = [SegmentType.Ramp, SegmentType.Relaxation, SegmentType.Descent, SegmentType.Recovery];

    /// <summary>
    /// Gets the mechanical model name passed to <see cref="MechanicalModelStepFactory"/>.
    /// </summary>
    protected abstract string MechanicalModelName { get; }

    /// <summary>
    /// Gets the minimum acceptable coefficient of determination (<c>R²</c>) for both reported and independently forward-simulated outputs.
    /// </summary>
    protected virtual double MinimumAcceptableRSquared => 0.90;

    /// <summary>
    /// Gets the maximum acceptable range-normalized RMSE (<c>NRMSE = RMSE / (max(σ_exp) - min(σ_exp))</c>).
    /// </summary>
    protected virtual double MaxAcceptableNormalizedRmse => 0.15;

    /// <summary>
    /// Gets the maximum allowed absolute discrepancy between <c>R²</c> reported by the curve fitter and <c>R²</c>
    /// independently recomputed from forward stress simulation.
    /// </summary>
    protected virtual double MaxRSquaredDiscrepancy => 0.02;

    /// <summary>
    /// Gets a value indicating whether the step consolidates all strain levels into a final output
    /// whose <see cref="MechanicalModelCurveFitOutput.CurveSegments"/> cover every matched cycle.
    /// </summary>
    protected virtual bool ConsolidatesAllCycles => false;

    /// <summary>
    /// Returns the exact number of outputs expected for a scenario, or <see langword="null"/> when the count is not contractually fixed.
    /// </summary>
    /// <param name="targetSegments">Scenario target segments.</param>
    /// <param name="cycles">Number of complete cycles present in the real specimen for the scenario.</param>
    /// <returns>The expected output count, if fixed.</returns>
    protected virtual int? ExpectedOutputCount(IReadOnlyList<SegmentType> targetSegments, int cycles) => null;

    /// <summary>
    /// Loads the segment sequence used by both acceptance scenarios.
    /// Defaults to the real porcine ACL specimen <c>LCA_02_07_21_L38_D11</c>.
    /// </summary>
    /// <returns>The loaded curve segments.</returns>
    protected virtual Task<CurveSegment[]> LoadSegmentsAsync()
        => GlobalServiceProvider.Provider.GetRequiredService<RealSpecimenSegmentLoader>().LoadAsync();

    /// <summary>
    /// Asserts model-specific physical validity of the fitted constitutive parameters.
    /// </summary>
    /// <param name="outputs">Every output emitted for the scenario.</param>
    protected abstract void AssertConstitutiveParameters(IReadOnlyList<MechanicalModelCurveFitOutput> outputs);

    /// <summary>
    /// Fits the <c>Ramp+Relaxation</c> scenario on the real specimen, exports forward-validation CSVs,
    /// and verifies constitutive parameters and statistical metrics.
    /// </summary>
    [Fact]
    public Task ExecuteAsync_RampAndRelaxation_OnRealSpecimen_ShouldFitPhysicallyValidParameters()
        => RunScenarioAsync(RampAndRelaxation);

    /// <summary>
    /// Fits the <c>Ramp+Relaxation+Descent+Recovery</c> scenario on the real specimen, exports forward-validation CSVs,
    /// and verifies constitutive parameters and statistical metrics.
    /// </summary>
    [Fact]
    [Trait("Category", "Slow")]
    public Task ExecuteAsync_RampRelaxationDescentAndRecovery_OnRealSpecimen_ShouldFitPhysicallyValidParameters()
        => RunScenarioAsync(RampRelaxationDescentAndRecovery);

    private async Task RunScenarioAsync(SegmentType[] targetSegments)
    {
        CurveSegment[] segments = await LoadSegmentsAsync();
        int cycles = RealSpecimenCycles.Count(segments, targetSegments);
        Assert.True(cycles > 0, $"The real specimen must contain at least one [{string.Join(", ", targetSegments)}] cycle.");

        MechanicalModelStepFactory factory = GlobalServiceProvider.Provider.GetRequiredService<MechanicalModelStepFactory>();
        List<MechanicalModelCurveFitOutput> outputs = ConsolidatesAllCycles
            ? await ExecuteConsolidatedStepAsync(factory, segments, targetSegments)
            : await ExecuteCyclesInParallelAsync(factory, segments, targetSegments);

        string scenarioKey = string.Join("_", targetSegments);
        string scenarioLabel = $"{MechanicalModelName} [{string.Join(", ", targetSegments)}]";
        Assert.True(outputs.Count > 0, $"{scenarioLabel}: the step emitted no output for {cycles} complete cycle(s).");

        int? expectedCount = ExpectedOutputCount(targetSegments, cycles);
        if (expectedCount is int expected)
            Assert.True(expected == outputs.Count, $"{scenarioLabel}: expected {expected} output(s) for {cycles} cycle(s) but got {outputs.Count}.");

        if (ConsolidatesAllCycles && cycles > 1)
        {
            int consolidatedSegments = outputs[^1].CurveSegments.Count;
            Assert.True(
                consolidatedSegments == cycles * targetSegments.Length,
                $"{scenarioLabel}: the final output must consolidate {cycles} cycle(s) ({cycles * targetSegments.Length} segments) but covers {consolidatedSegments}.");
        }

        CurveFitForwardValidator validator = GlobalServiceProvider.Provider.GetRequiredService<CurveFitForwardValidator>();
        string outputRootDirectory = ResolveValidationOutputDirectory();
        bool writePointwiseCsv = ShouldWritePointwiseCsv();

        // Validate all outputs in parallel and persist diagnostic CSVs before asserting accuracy thresholds,
        // ensuring full diagnostics remain available even when a model fails an accuracy gate.
        Task<CurveFitValidationReport>[] validationTasks = new Task<CurveFitValidationReport>[outputs.Count];
        for (int i = 0; i < outputs.Count; i++)
        {
            int outputIndex = i;
            MechanicalModelCurveFitOutput currentOutput = outputs[outputIndex];
            validationTasks[outputIndex] = validator.ValidateAndWriteCsvAsync(
                MechanicalModelName,
                scenarioKey,
                outputIndex,
                targetSegments,
                currentOutput,
                outputRootDirectory,
                writePointwiseCsv);
        }

        CurveFitValidationReport[] reports = await Task.WhenAll(validationTasks);

        string summaryCsvPath = await validator.WriteScenarioSummaryCsvAsync(
            outputRootDirectory,
            MechanicalModelName,
            scenarioKey,
            reports);
        bool summaryExists = File.Exists(summaryCsvPath);
        Assert.True(summaryExists, $"{scenarioLabel}: Expected scenario summary CSV at '{summaryCsvPath}'.");

        for (int i = 0; i < outputs.Count; i++)
        {
            string context = $"{scenarioLabel} output #{i} ({outputs[i].RampTimeConsideration})";
            CurveFitStatisticsAssertions.AssertReportedStatisticsAndConfidenceIntervals(context, outputs[i]);
            CurveFitStatisticsAssertions.AssertForwardSimulationAndParity(
                context,
                reports[i],
                MinimumAcceptableRSquared,
                MaxAcceptableNormalizedRmse,
                MaxRSquaredDiscrepancy,
                expectPointwiseCsv: writePointwiseCsv);
        }

        AssertConstitutiveParameters(outputs);
    }

    private async Task<List<MechanicalModelCurveFitOutput>> ExecuteConsolidatedStepAsync(
        MechanicalModelStepFactory factory,
        CurveSegment[] segments,
        SegmentType[] targetSegments)
    {
        (IMechanicalModelCurveFitterStep step, _) =
            factory.CreateCurveFitterStep(MechanicalModelName, targetSegments, CurveFitterType.Alglib, MinimumAcceptableRSquared);

        List<MechanicalModelCurveFitOutput> outputs = [];
        await using (step)
        {
            await foreach (MechanicalModelCurveFitOutput output in step.ExecuteAsync(segments))
                outputs.Add(output);
        }

        return outputs;
    }

    private async Task<List<MechanicalModelCurveFitOutput>> ExecuteCyclesInParallelAsync(
        MechanicalModelStepFactory factory,
        CurveSegment[] segments,
        SegmentType[] targetSegments)
    {
        (IMechanicalModelCurveFitterStep initialStep, Func<CurveSegment, CurveSegment[]?> aggregateSegments) =
            factory.CreateCurveFitterStep(MechanicalModelName, targetSegments, CurveFitterType.Alglib, MinimumAcceptableRSquared);

        List<CurveSegment[]> matchedCycles = [];
        foreach (CurveSegment segment in segments)
        {
            CurveSegment[]? completedCycle = aggregateSegments(segment);
            if (completedCycle is not null)
                matchedCycles.Add(completedCycle);
        }

        if (matchedCycles.Count == 0)
        {
            await initialStep.DisposeAsync();
            return [];
        }

        if (matchedCycles.Count == 1)
        {
            List<MechanicalModelCurveFitOutput> singleOutputs = [];
            await using (initialStep)
            {
                await foreach (MechanicalModelCurveFitOutput output in initialStep.ExecuteAsync(matchedCycles[0]))
                    singleOutputs.Add(output);
            }

            return singleOutputs;
        }

        await initialStep.DisposeAsync();

        List<MechanicalModelCurveFitOutput>[] outputsPerCycle = new List<MechanicalModelCurveFitOutput>[matchedCycles.Count];
        ParallelOptions parallelOptions = new() { MaxDegreeOfParallelism = Math.Min(matchedCycles.Count, Environment.ProcessorCount) };

        await Parallel.ForEachAsync(Enumerable.Range(0, matchedCycles.Count), parallelOptions, async (cycleIndex, ct) =>
        {
            (IMechanicalModelCurveFitterStep cycleStep, _) =
                factory.CreateCurveFitterStep(MechanicalModelName, targetSegments, CurveFitterType.Alglib, MinimumAcceptableRSquared);

            List<MechanicalModelCurveFitOutput> cycleOutputs = [];
            await using (cycleStep)
            {
                await foreach (MechanicalModelCurveFitOutput output in cycleStep.ExecuteAsync(matchedCycles[cycleIndex], ct))
                    cycleOutputs.Add(output);
            }

            outputsPerCycle[cycleIndex] = cycleOutputs;
        });

        List<MechanicalModelCurveFitOutput> orderedOutputs = [];
        for (int i = 0; i < outputsPerCycle.Length; i++)
            orderedOutputs.AddRange(outputsPerCycle[i]);

        return orderedOutputs;
    }

    private static bool ShouldWritePointwiseCsv()
    {
        string? skipFlag = Environment.GetEnvironmentVariable("CURVE_FITTER_SKIP_POINTWISE_CSV");
        bool skip = string.Equals(skipFlag, "true", StringComparison.OrdinalIgnoreCase);
        return !skip;
    }

    private static string ResolveValidationOutputDirectory()
    {
        string? configuredDirectory = Environment.GetEnvironmentVariable("CURVE_FITTER_VALIDATION_OUTPUT_DIR");
        if (!string.IsNullOrWhiteSpace(configuredDirectory))
            return configuredDirectory;

        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            string solutionPath = Path.Combine(current.FullName, "MelloSilveiraTools.sln");
            bool hasSolution = File.Exists(solutionPath);
            if (hasSolution)
                return Path.Combine(current.FullName, "TestResults", "CurveFitterValidation");

            current = current.Parent;
        }

        return Path.Combine(AppContext.BaseDirectory, "TestResults", "CurveFitterValidation");
    }
}
