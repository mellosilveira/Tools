using MelloSilveiraTools.Core.Providers;
using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.TypeResolvers;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExtensionMethods;
using System.Globalization;
using System.Text;

namespace AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps;

/// <summary>
/// Independently validates fitted <see cref="MechanicalModelCurveFitOutput"/> instances by performing forward stress
/// evaluation from experimental time and strain trajectories, computing pointwise absolute and percentage errors,
/// recomputing goodness-of-fit statistics, and persisting diagnostic CSV reports.
/// </summary>
/// <param name="goodnessOfFitCalculator">Production statistical calculator used to recompute RMSE, Adjusted R², AIC, and BIC.</param>
/// <param name="calculatorFactory">Factory resolving production <see cref="IMechanicalModelCalculatorFacade"/> instances.</param>
/// <param name="serviceLocator">Service locator resolving keyed <see cref="IMechanicalModelTypeResolver"/> services.</param>
public sealed class CurveFitForwardValidator(
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    IMechanicalModelCalculatorFactory calculatorFactory,
    ServiceLocator serviceLocator)
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    private const string PointwiseCsvHeader =
        "CycleIndex,SegmentType,RawTime,NormalizedTime,ExperimentalStrain,ExperimentalStress,CalculatedStress,SignedError,AbsoluteError,PercentageError,PeakNormalizedPercentageError";

    private const string SummaryCsvHeader =
        "OutputIndex,RampTimeConsideration,SampleCount,ParameterCount,ReportedRSquared,SimulatedRSquared,RSquaredDelta,ReportedAdjustedRSquared,SimulatedAdjustedRSquared,ReportedRss,SimulatedRss,ReportedRmse,SimulatedRmse,Nrmse,Mae,MaxAbsError,P95AbsError,MeanSignedError,MapePercent,PeakStressErrorPercent,FinalStressErrorPercent,ReportedAic,SimulatedAic,ReportedBic,SimulatedBic,PointwiseCsvFile";

    /// <summary>
    /// Evaluates <paramref name="output"/> in forward mode across all experimental points in <see cref="MechanicalModelCurveFitOutput.CurveSegments"/>,
    /// writes a pointwise CSV comparison file, and returns the full statistical validation report.
    /// </summary>
    /// <param name="mechanicalModelName">Constitutive model identifier.</param>
    /// <param name="scenarioName">Human-readable scenario identifier used for directory organization.</param>
    /// <param name="outputIndex">Zero-based index of the output within the scenario.</param>
    /// <param name="targetSegments">Target segment pattern forming one cycle.</param>
    /// <param name="output">Curve-fitter output to validate.</param>
    /// <param name="outputRootDirectory">Root directory where validation CSV files will be persisted.</param>
    /// <param name="writePointwiseCsv">Whether to write the detailed pointwise CSV file to disk. Defaults to <see langword="true"/>.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The complete <see cref="CurveFitValidationReport"/>.</returns>
    public async Task<CurveFitValidationReport> ValidateAndWriteCsvAsync(
        string mechanicalModelName,
        string scenarioName,
        int outputIndex,
        IReadOnlyList<SegmentType> targetSegments,
        MechanicalModelCurveFitOutput output,
        string outputRootDirectory,
        bool writePointwiseCsv = true,
        CancellationToken cancellationToken = default)
    {
        IMechanicalModelTypeResolver typeResolver = serviceLocator.GetRequiredKeyedService<IMechanicalModelTypeResolver>(mechanicalModelName);
        IReadOnlyList<CurveSegment[]> cycles = PartitionIntoCycles(output.CurveSegments);
        List<CurveFitPointComparison> points = EvaluateAllCycles(typeResolver, cycles, output, cancellationToken);

        int pointCount = points.Count;
        if (pointCount == 0)
            throw new InvalidOperationException($"{mechanicalModelName} ({scenarioName}) output #{outputIndex} produced zero experimental points for forward validation.");

        double[] observedStresses = new double[pointCount];
        double[] calculatedStresses = new double[pointCount];

        double minObservedStress = double.PositiveInfinity;
        double maxObservedStress = double.NegativeInfinity;
        int peakIndex = 0;

        for (int i = 0; i < pointCount; i++)
        {
            CurveFitPointComparison point = points[i];
            observedStresses[i] = point.ExperimentalStress;
            calculatedStresses[i] = point.CalculatedStress;

            if (point.ExperimentalStress < minObservedStress)
                minObservedStress = point.ExperimentalStress;

            if (point.ExperimentalStress > maxObservedStress)
            {
                maxObservedStress = point.ExperimentalStress;
                peakIndex = i;
            }
        }

        int parameterCount = output.GoodnessOfFit.ParameterCount > 0 ? output.GoodnessOfFit.ParameterCount : output.ConfidenceIntervals.Count;
        GoodnessOfFitMetrics simulatedMetrics = goodnessOfFitCalculator.Calculate(observedStresses, calculatedStresses, parameterCount);
        double simulatedRSquared = simulatedMetrics.RSquared;

        (double meanAbsoluteError, double maxAbsError, double p95AbsoluteError, double meanSignedError, double? meanAbsolutePercentageError) = ComputeErrorStats(points);

        double stressRange = maxObservedStress - minObservedStress;
        double normalizedRmse = stressRange > MathematicConstants.Tolerance
            ? simulatedMetrics.RootMeanSquaredError / stressRange
            : 0.0;

        CurveFitPointComparison peakPoint = points[peakIndex];
        double peakStressErrorPercent = peakPoint.PercentageError ?? peakPoint.PeakNormalizedPercentageError;

        CurveFitPointComparison finalPoint = points[^1];
        double finalStressErrorPercent = finalPoint.PercentageError ?? finalPoint.PeakNormalizedPercentageError;

        IReadOnlyList<PhaseErrorSummary> phaseSummaries = BuildPhaseSummaries(points);

        string csvPath = string.Empty;
        if (writePointwiseCsv)
        {
            string scenarioDirectory = Path.Combine(outputRootDirectory, SanitizeFileSegment(mechanicalModelName), SanitizeFileSegment(scenarioName));
            Directory.CreateDirectory(scenarioDirectory);

            string fileName = $"output_{outputIndex:D2}_{output.RampTimeConsideration}.csv";
            csvPath = Path.Combine(scenarioDirectory, fileName);
            await WritePointwiseCsvAsync(csvPath, points, cancellationToken).ConfigureAwait(false);
        }

        return new CurveFitValidationReport(
            mechanicalModelName,
            scenarioName,
            outputIndex,
            output.RampTimeConsideration,
            output.GoodnessOfFit.RSquared,
            simulatedRSquared,
            output.GoodnessOfFit,
            simulatedMetrics,
            meanAbsoluteError,
            maxAbsError,
            p95AbsoluteError,
            normalizedRmse,
            meanSignedError,
            meanAbsolutePercentageError,
            peakStressErrorPercent,
            finalStressErrorPercent,
            phaseSummaries,
            points,
            csvPath);
    }

    /// <summary>
    /// Writes a scenario-level <c>summary.csv</c> comparing reported versus forward-simulated statistics for all outputs.
    /// </summary>
    /// <param name="outputRootDirectory">Root directory for validation CSV artifacts.</param>
    /// <param name="mechanicalModelName">Constitutive model identifier.</param>
    /// <param name="scenarioName">Human-readable scenario identifier.</param>
    /// <param name="reports">Validation reports generated for every output in the scenario.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The absolute path of the generated <c>summary.csv</c>.</returns>
    public async Task<string> WriteScenarioSummaryCsvAsync(
        string outputRootDirectory,
        string mechanicalModelName,
        string scenarioName,
        IReadOnlyList<CurveFitValidationReport> reports,
        CancellationToken cancellationToken = default)
    {
        string scenarioDirectory = Path.Combine(outputRootDirectory, SanitizeFileSegment(mechanicalModelName), SanitizeFileSegment(scenarioName));
        Directory.CreateDirectory(scenarioDirectory);

        string summaryPath = Path.Combine(scenarioDirectory, "summary.csv");
        await using StreamWriter writer = new(summaryPath, append: false, Utf8NoBom, bufferSize: 65536);
        writer.WriteLine(SummaryCsvHeader);
        StringBuilder lineBuilder = new(256);

        for (int i = 0; i < reports.Count; i++)
        {
            CurveFitValidationReport r = reports[i];
            double r2Delta = r.ReportedRSquared - r.SimulatedRSquared;
            string csvFileName = Path.GetFileName(r.PointwiseCsvPath);
            lineBuilder.Clear();
            lineBuilder.Append(CultureInfo.InvariantCulture, $"{r.OutputIndex},{r.RampTimeConsideration},{r.SimulatedMetrics.SampleCount},{r.SimulatedMetrics.ParameterCount},{r.ReportedRSquared:G17},{r.SimulatedRSquared:G17},{r2Delta:G17},{r.ReportedMetrics.AdjustedRSquared:G17},{r.SimulatedMetrics.AdjustedRSquared:G17},{r.ReportedMetrics.ResidualSumOfSquares:G17},{r.SimulatedMetrics.ResidualSumOfSquares:G17},{r.ReportedMetrics.RootMeanSquaredError:G17},{r.SimulatedMetrics.RootMeanSquaredError:G17},{r.NormalizedRootMeanSquaredError:G17},{r.MeanAbsoluteError:G17},{r.MaxAbsoluteError:G17},{r.P95AbsoluteError:G17},{r.MeanSignedError:G17},{FormatNullableDouble(r.MeanAbsolutePercentageError)},{r.PeakStressErrorPercent:G17},{r.FinalStressErrorPercent:G17},{r.ReportedMetrics.Aic:G17},{r.SimulatedMetrics.Aic:G17},{r.ReportedMetrics.Bic:G17},{r.SimulatedMetrics.Bic:G17},{csvFileName}");
            writer.WriteLine(lineBuilder);
        }

        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
        return summaryPath;
    }

    private List<CurveFitPointComparison> EvaluateAllCycles(
        IMechanicalModelTypeResolver typeResolver,
        IReadOnlyList<CurveSegment[]> cycles,
        MechanicalModelCurveFitOutput output,
        CancellationToken cancellationToken)
    {
        int expectedPointCount = 0;
        for (int c = 0; c < cycles.Count; c++)
        {
            for (int s = 0; s < cycles[c].Length; s++)
                expectedPointCount += cycles[c][s].TimePoints.Length;
        }

        List<CurveFitPointComparison> points = new(expectedPointCount);
        ParallelOptions parallelOptions = new() { CancellationToken = cancellationToken };

        for (int cycleIndex = 0; cycleIndex < cycles.Count; cycleIndex++)
        {
            CurveSegment[] cycle = cycles[cycleIndex];
            CurveSegment combinedSegment = cycle.Combine();
            double? effectiveRampTime = null;
            if (output.RampTimeConsideration is not RampTimeConsideration.Disregard)
            {
                double rampTime = 0.0;
                for (int s = 0; s < cycle.Length; s++)
                {
                    if (cycle[s].Type == SegmentType.Ramp)
                    {
                        rampTime = cycle[s].GetRampTime();
                        break;
                    }
                }

                effectiveRampTime = rampTime;
            }

            ReadOnlySpan<double> combinedTimesSpan = combinedSegment.TimePoints.Span;
            double initialTime = combinedTimesSpan[0];
            double finalTime = combinedTimesSpan[^1];
            double timeSpan = finalTime - initialTime;

            GenericMechanicalModelInput modelInput = new()
            {
                MechanicalModelName = typeResolver.MechanicalModelName,
                AcceptedStrainRange = output.AcceptedRange,
                LoadResponseRelationship = output.LoadResponseRelationship,
                ViscoelasticEffect = output.ViscoelasticEffect,
                RampTimeConsideration = output.RampTimeConsideration,
                RampTime = effectiveRampTime,
                Strain = CreateInterpolatedParameter(combinedSegment.TimePoints, combinedSegment.ExperimentalStrain),
                Stress = new MechanicalParameter(combinedSegment.ExperimentalStress.Span[0]),
                TimeStep = CalculateIntegrationTimeStep(combinedTimesSpan, timeSpan, effectiveRampTime),
                ConstitutiveParameters = output.ConstitutiveParameters
            };

            IMechanicalModelCalculatorFacade facade = calculatorFactory.CreateCalculatorFacade(typeResolver, modelInput);
            double peakStress = FindMaxAbsoluteStress(combinedSegment.ExperimentalStress.Span);

            int totalPoints = combinedSegment.TimePoints.Length;
            (SegmentType Type, double RawTime)[] pointMetadata = BuildCyclePointMetadata(cycle, totalPoints);
            CurveFitPointComparison[] cyclePoints = new CurveFitPointComparison[totalPoints];
            int currentCycleIndex = cycleIndex;

            Parallel.For(0, totalPoints, parallelOptions, index =>
            {
                (SegmentType segmentType, double rawTime) = pointMetadata[index];
                double normalizedTime = combinedSegment.TimePoints.Span[index];
                double experimentalStrain = combinedSegment.ExperimentalStrain.Span[index];
                double experimentalStress = combinedSegment.ExperimentalStress.Span[index];
                double calculatedStress = facade.CalculateStress(modelInput, normalizedTime);

                double signedError = calculatedStress - experimentalStress;
                double absoluteError = Math.Abs(signedError);
                double absExperimentalStress = Math.Abs(experimentalStress);
                double? percentageError = absExperimentalStress > MathematicConstants.Tolerance
                    ? (absoluteError / absExperimentalStress) * 100.0
                    : null;
                double peakNormalizedPctError = peakStress > MathematicConstants.Tolerance
                    ? (absoluteError / peakStress) * 100.0
                    : 0.0;

                cyclePoints[index] = new CurveFitPointComparison(
                    currentCycleIndex,
                    segmentType,
                    rawTime,
                    normalizedTime,
                    experimentalStrain,
                    experimentalStress,
                    calculatedStress,
                    signedError,
                    absoluteError,
                    percentageError,
                    peakNormalizedPctError);
            });

            points.AddRange(cyclePoints);
        }

        return points;
    }

    private static (SegmentType Type, double RawTime)[] BuildCyclePointMetadata(CurveSegment[] cycle, int totalPoints)
    {
        (SegmentType Type, double RawTime)[] metadata = new (SegmentType Type, double RawTime)[totalPoints];
        int offset = 0;

        for (int segIdx = 0; segIdx < cycle.Length; segIdx++)
        {
            CurveSegment rawSegment = cycle[segIdx];
            ReadOnlySpan<double> rawTimes = rawSegment.TimePoints.Span;
            for (int ptIdx = 0; ptIdx < rawTimes.Length && offset < totalPoints; ptIdx++)
            {
                metadata[offset] = (rawSegment.Type, rawTimes[ptIdx]);
                offset++;
            }
        }

        return metadata;
    }

    private static IReadOnlyList<CurveSegment[]> PartitionIntoCycles(IReadOnlyList<CurveSegment> segments)
    {
        if (segments.Count == 0)
            return [];

        List<CurveSegment[]> cycles = [];
        List<CurveSegment> current = [];
        for (int i = 0; i < segments.Count; i++)
        {
            CurveSegment segment = segments[i];
            if (current.Count > 0 && (int)segment.Type <= (int)current[^1].Type)
            {
                cycles.Add([.. current]);
                current.Clear();
            }

            current.Add(segment);
        }

        if (current.Count > 0)
            cycles.Add([.. current]);

        return cycles;
    }

    private static IReadOnlyList<PhaseErrorSummary> BuildPhaseSummaries(IReadOnlyList<CurveFitPointComparison> points)
    {
        Dictionary<SegmentType, List<CurveFitPointComparison>> grouped = [];
        for (int i = 0; i < points.Count; i++)
        {
            CurveFitPointComparison point = points[i];
            if (!grouped.TryGetValue(point.SegmentType, out List<CurveFitPointComparison>? bucket))
            {
                bucket = [];
                grouped[point.SegmentType] = bucket;
            }

            bucket.Add(point);
        }

        List<PhaseErrorSummary> summaries = new(grouped.Count);
        foreach ((SegmentType segmentType, List<CurveFitPointComparison> phasePoints) in grouped.OrderBy(static kv => (int)kv.Key))
        {
            (double mae, double maxAbs, double p95, double meanSigned, double? mape) = ComputeErrorStats(phasePoints);
            summaries.Add(new PhaseErrorSummary(segmentType, phasePoints.Count, mae, maxAbs, p95, meanSigned, mape));
        }

        return summaries;
    }

    private static (double Mae, double MaxAbs, double P95, double MeanSigned, double? Mape) ComputeErrorStats(IReadOnlyList<CurveFitPointComparison> points)
    {
        int count = points.Count;
        double[] absErrors = new double[count];
        double sumAbs = 0.0;
        double sumSigned = 0.0;
        double maxAbs = 0.0;
        double sumPct = 0.0;
        int validPctCount = 0;

        for (int i = 0; i < count; i++)
        {
            CurveFitPointComparison pt = points[i];
            absErrors[i] = pt.AbsoluteError;
            sumAbs += pt.AbsoluteError;
            sumSigned += pt.SignedError;
            if (pt.AbsoluteError > maxAbs)
                maxAbs = pt.AbsoluteError;

            if (pt.PercentageError is double pct)
            {
                sumPct += pct;
                validPctCount++;
            }
        }

        double p95 = ComputePercentileInPlace(absErrors, 0.95);
        double? mape = validPctCount > 0 ? sumPct / validPctCount : null;
        return (sumAbs / count, maxAbs, p95, sumSigned / count, mape);
    }

    private static async Task WritePointwiseCsvAsync(
        string csvPath,
        IReadOnlyList<CurveFitPointComparison> points,
        CancellationToken cancellationToken)
    {
        await using StreamWriter writer = new(csvPath, append: false, Utf8NoBom, bufferSize: 65536);
        writer.WriteLine(PointwiseCsvHeader);
        StringBuilder lineBuilder = new(192);

        for (int i = 0; i < points.Count; i++)
        {
            CurveFitPointComparison p = points[i];
            lineBuilder.Clear();
            lineBuilder.Append(CultureInfo.InvariantCulture, $"{p.CycleIndex},{p.SegmentType},{p.RawTime:G17},{p.NormalizedTime:G17},{p.ExperimentalStrain:G17},{p.ExperimentalStress:G17},{p.CalculatedStress:G17},{p.SignedError:G17},{p.AbsoluteError:G17},{FormatNullableDouble(p.PercentageError)},{p.PeakNormalizedPercentageError:G17}");
            writer.WriteLine(lineBuilder);
        }

        await writer.FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    private static double ComputePercentileInPlace(double[] values, double percentile)
    {
        if (values.Length == 0)
            return 0.0;

        Array.Sort(values);

        double rank = percentile * (values.Length - 1);
        int lowerIndex = (int)Math.Floor(rank);
        int upperIndex = (int)Math.Ceiling(rank);
        if (lowerIndex == upperIndex)
            return values[lowerIndex];

        double weight = rank - lowerIndex;
        return values[lowerIndex] + (weight * (values[upperIndex] - values[lowerIndex]));
    }

    private static double FindMaxAbsoluteStress(ReadOnlySpan<double> stresses)
    {
        double max = 0.0;
        for (int i = 0; i < stresses.Length; i++)
        {
            double absValue = Math.Abs(stresses[i]);
            if (absValue > max)
                max = absValue;
        }

        return max;
    }

    private static double CalculateIntegrationTimeStep(ReadOnlySpan<double> timePoints, double timeSpan, double? rampTime)
    {
        if (timePoints.Length <= 1 || timeSpan <= 0.0)
            return 0.0;

        double minPositiveStep = timeSpan;
        for (int i = 1; i < timePoints.Length; i++)
        {
            double dt = timePoints[i] - timePoints[i - 1];
            if (dt > 0.0 && dt < minPositiveStep)
                minPositiveStep = dt;
        }

        double targetStep = Math.Max(minPositiveStep, timeSpan / 150.0);
        if (rampTime is > 0.0)
            targetStep = Math.Min(targetStep, rampTime.Value / 4.0);

        return targetStep;
    }

    private static MechanicalParameter CreateInterpolatedParameter(ReadOnlyMemory<double> timePoints, ReadOnlyMemory<double> values)
    {
        ReadOnlySpan<double> timeSpan = timePoints.Span;
        ReadOnlySpan<double> valueSpan = values.Span;
        double initialValue = valueSpan[0];

        bool hasActiveDerivative = false;
        double activeDerivativeStart = 0.0;
        double activeDerivativeEnd = 0.0;
        for (int i = 1; i < timeSpan.Length; i++)
        {
            if (valueSpan[i] == valueSpan[i - 1])
                continue;

            if (!hasActiveDerivative)
            {
                activeDerivativeStart = timeSpan[i - 1];
                hasActiveDerivative = true;
            }

            activeDerivativeEnd = timeSpan[i];
        }

        GenericFunction deltaExpression = new(
            null,
            null,
            time =>
            {
                double interpolatedValue = EvaluatePiecewiseLinear(timePoints.Span, values.Span, time);
                return interpolatedValue - initialValue;
            },
            time => EvaluatePiecewiseLinearDerivative(timePoints.Span, values.Span, time, hasActiveDerivative, activeDerivativeStart, activeDerivativeEnd));

        return new MechanicalParameter(initialValue, deltaExpression);
    }

    private static double EvaluatePiecewiseLinear(ReadOnlySpan<double> timePoints, ReadOnlySpan<double> values, double time)
    {
        if (time <= timePoints[0])
            return values[0];

        if (time >= timePoints[^1])
            return values[^1];

        int index = timePoints.BinarySearch(time);
        if (index >= 0)
            return values[index];

        int upperIndex = ~index;
        int lowerIndex = upperIndex - 1;
        double dt = timePoints[upperIndex] - timePoints[lowerIndex];
        if (dt <= 0.0)
            return values[lowerIndex];

        double fraction = (time - timePoints[lowerIndex]) / dt;
        return values[lowerIndex] + (fraction * (values[upperIndex] - values[lowerIndex]));
    }

    private static double EvaluatePiecewiseLinearDerivative(
        ReadOnlySpan<double> timePoints,
        ReadOnlySpan<double> values,
        double time,
        bool hasActiveDerivative,
        double activeDerivativeStart,
        double activeDerivativeEnd)
    {
        if (!hasActiveDerivative || time < activeDerivativeStart || time > activeDerivativeEnd)
            return 0.0;

        int index = timePoints.BinarySearch(time);
        int lowerIndex;
        int upperIndex;
        if (index >= 0)
        {
            lowerIndex = index + 1 >= timePoints.Length ? index - 1 : index;
            upperIndex = lowerIndex + 1;
        }
        else
        {
            upperIndex = ~index;
            lowerIndex = upperIndex - 1;
        }

        double dt = timePoints[upperIndex] - timePoints[lowerIndex];
        return dt > 0.0 ? (values[upperIndex] - values[lowerIndex]) / dt : 0.0;
    }

    private static string SanitizeFileSegment(string raw)
    {
        StringBuilder builder = new(raw.Length);
        for (int i = 0; i < raw.Length; i++)
        {
            char c = raw[i];
            bool isLetterOrDigit = char.IsLetterOrDigit(c);
            bool isAllowed = isLetterOrDigit || c is '_' or '-';
            builder.Append(isAllowed ? c : '_');
        }

        return builder.ToString();
    }

    private static string FormatDouble(double value) => value.ToString("G17", CultureInfo.InvariantCulture);

    private static string FormatNullableDouble(double? value)
        => value.HasValue ? FormatDouble(value.Value) : string.Empty;
}
