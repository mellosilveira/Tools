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
        IReadOnlyList<CurveSegment[]> cycles = PartitionIntoCycles(output.CurveSegments, targetSegments);
        List<CurveFitPointComparison> points = EvaluateAllCycles(typeResolver, cycles, output, cancellationToken);

        int pointCount = points.Count;
        double[] observedStresses = new double[pointCount];
        double[] calculatedStresses = new double[pointCount];
        double[] absoluteErrors = new double[pointCount];

        double sumAbsError = 0.0;
        double sumSignedError = 0.0;
        double maxAbsError = 0.0;
        double sumPercentageError = 0.0;
        int validPercentageCount = 0;

        double minObservedStress = double.PositiveInfinity;
        double maxObservedStress = double.NegativeInfinity;
        int peakIndex = 0;

        for (int i = 0; i < pointCount; i++)
        {
            CurveFitPointComparison point = points[i];
            observedStresses[i] = point.ExperimentalStress;
            calculatedStresses[i] = point.CalculatedStress;
            absoluteErrors[i] = point.AbsoluteError;

            sumAbsError += point.AbsoluteError;
            sumSignedError += point.SignedError;
            if (point.AbsoluteError > maxAbsError)
                maxAbsError = point.AbsoluteError;

            if (point.PercentageError is double pctError)
            {
                sumPercentageError += pctError;
                validPercentageCount++;
            }

            if (point.ExperimentalStress < minObservedStress)
                minObservedStress = point.ExperimentalStress;

            if (point.ExperimentalStress > maxObservedStress)
            {
                maxObservedStress = point.ExperimentalStress;
                peakIndex = i;
            }
        }

        int parameterCount = output.ConfidenceIntervals.Count;
        GoodnessOfFitMetrics simulatedMetrics = goodnessOfFitCalculator.Calculate(observedStresses, calculatedStresses, parameterCount);
        double simulatedRSquared = AcceptanceTestHelpers.CalculateRSquared(observedStresses, calculatedStresses);

        double meanAbsoluteError = pointCount > 0 ? sumAbsError / pointCount : 0.0;
        double meanSignedError = pointCount > 0 ? sumSignedError / pointCount : 0.0;
        double p95AbsoluteError = ComputePercentile(absoluteErrors, 0.95);
        double? meanAbsolutePercentageError = validPercentageCount > 0 ? sumPercentageError / validPercentageCount : null;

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
        StringBuilder builder = new(capacity: 256 + (reports.Count * 256));
        builder.AppendLine(SummaryCsvHeader);

        for (int i = 0; i < reports.Count; i++)
        {
            CurveFitValidationReport r = reports[i];
            double r2Delta = r.ReportedRSquared - r.SimulatedRSquared;
            string csvFileName = Path.GetFileName(r.PointwiseCsvPath);

            builder
                .Append(r.OutputIndex.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(r.RampTimeConsideration).Append(',')
                .Append(r.SimulatedMetrics.SampleCount.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(r.SimulatedMetrics.ParameterCount.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(FormatDouble(r.ReportedRSquared)).Append(',')
                .Append(FormatDouble(r.SimulatedRSquared)).Append(',')
                .Append(FormatDouble(r2Delta)).Append(',')
                .Append(FormatDouble(r.ReportedMetrics.AdjustedRSquared)).Append(',')
                .Append(FormatDouble(r.SimulatedMetrics.AdjustedRSquared)).Append(',')
                .Append(FormatDouble(r.ReportedMetrics.ResidualSumOfSquares)).Append(',')
                .Append(FormatDouble(r.SimulatedMetrics.ResidualSumOfSquares)).Append(',')
                .Append(FormatDouble(r.ReportedMetrics.RootMeanSquaredError)).Append(',')
                .Append(FormatDouble(r.SimulatedMetrics.RootMeanSquaredError)).Append(',')
                .Append(FormatDouble(r.NormalizedRootMeanSquaredError)).Append(',')
                .Append(FormatDouble(r.MeanAbsoluteError)).Append(',')
                .Append(FormatDouble(r.MaxAbsoluteError)).Append(',')
                .Append(FormatDouble(r.P95AbsoluteError)).Append(',')
                .Append(FormatDouble(r.MeanSignedError)).Append(',')
                .Append(FormatNullableDouble(r.MeanAbsolutePercentageError)).Append(',')
                .Append(FormatDouble(r.PeakStressErrorPercent)).Append(',')
                .Append(FormatDouble(r.FinalStressErrorPercent)).Append(',')
                .Append(FormatDouble(r.ReportedMetrics.Aic)).Append(',')
                .Append(FormatDouble(r.SimulatedMetrics.Aic)).Append(',')
                .Append(FormatDouble(r.ReportedMetrics.Bic)).Append(',')
                .Append(FormatDouble(r.SimulatedMetrics.Bic)).Append(',')
                .AppendLine(csvFileName);
        }

        await File.WriteAllTextAsync(summaryPath, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken).ConfigureAwait(false);
        return summaryPath;
    }

    private List<CurveFitPointComparison> EvaluateAllCycles(
        IMechanicalModelTypeResolver typeResolver,
        IReadOnlyList<CurveSegment[]> cycles,
        MechanicalModelCurveFitOutput output,
        CancellationToken cancellationToken)
    {
        List<CurveFitPointComparison> points = [];
        ParallelOptions parallelOptions = new() { CancellationToken = cancellationToken };

        for (int cycleIndex = 0; cycleIndex < cycles.Count; cycleIndex++)
        {
            CurveSegment[] cycle = cycles[cycleIndex];
            CurveSegment combinedSegment = cycle.Combine();
            double? rampTime = cycle.GetFirstRampTime();
            double? effectiveRampTime = output.RampTimeConsideration is RampTimeConsideration.Disregard ? null : rampTime;

            double initialTime = combinedSegment.TimePoints[0];
            double finalTime = combinedSegment.TimePoints[^1];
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
                Stress = new MechanicalParameter(combinedSegment.ExperimentalStress[0]),
                TimeStep = CalculateIntegrationTimeStep(combinedSegment.TimePoints, timeSpan, effectiveRampTime),
                ConstitutiveParameters = output.ConstitutiveParameters
            };

            IMechanicalModelCalculatorFacade facade = calculatorFactory.CreateCalculatorFacade(typeResolver, modelInput);
            double peakStress = FindMaxAbsoluteStress(combinedSegment.ExperimentalStress);

            int totalPoints = combinedSegment.TimePoints.Length;
            (SegmentType Type, double RawTime)[] pointMetadata = BuildCyclePointMetadata(cycle, totalPoints);
            CurveFitPointComparison[] cyclePoints = new CurveFitPointComparison[totalPoints];
            int currentCycleIndex = cycleIndex;

            Parallel.For(0, totalPoints, parallelOptions, index =>
            {
                (SegmentType segmentType, double rawTime) = pointMetadata[index];
                double normalizedTime = combinedSegment.TimePoints[index];
                double experimentalStrain = combinedSegment.ExperimentalStrain[index];
                double experimentalStress = combinedSegment.ExperimentalStress[index];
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
            for (int ptIdx = 0; ptIdx < rawSegment.TimePoints.Length && offset < totalPoints; ptIdx++)
            {
                metadata[offset] = (rawSegment.Type, rawSegment.TimePoints[ptIdx]);
                offset++;
            }
        }

        return metadata;
    }

    private static IReadOnlyList<CurveSegment[]> PartitionIntoCycles(
        IReadOnlyList<CurveSegment> segments,
        IReadOnlyList<SegmentType> targetSegments)
    {
        if (targetSegments.Count == 0 || segments.Count <= targetSegments.Count)
            return [[.. segments]];

        if (segments.Count % targetSegments.Count != 0)
            return [[.. segments]];

        int cycleLength = targetSegments.Count;
        int cycleCount = segments.Count / cycleLength;
        CurveSegment[][] cycles = new CurveSegment[cycleCount][];

        for (int c = 0; c < cycleCount; c++)
        {
            CurveSegment[] cycle = new CurveSegment[cycleLength];
            for (int k = 0; k < cycleLength; k++)
                cycle[k] = segments[(c * cycleLength) + k];

            cycles[c] = cycle;
        }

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
            int count = phasePoints.Count;
            double[] absErrors = new double[count];
            double sumAbs = 0.0;
            double sumSigned = 0.0;
            double maxAbs = 0.0;
            double sumPct = 0.0;
            int validPctCount = 0;

            for (int i = 0; i < count; i++)
            {
                CurveFitPointComparison pt = phasePoints[i];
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

            double p95 = ComputePercentile(absErrors, 0.95);
            double? mape = validPctCount > 0 ? sumPct / validPctCount : null;
            summaries.Add(new PhaseErrorSummary(segmentType, count, sumAbs / count, maxAbs, p95, sumSigned / count, mape));
        }

        return summaries;
    }

    private static async Task WritePointwiseCsvAsync(
        string csvPath,
        IReadOnlyList<CurveFitPointComparison> points,
        CancellationToken cancellationToken)
    {
        StringBuilder builder = new(capacity: 256 + (points.Count * 160));
        builder.AppendLine(PointwiseCsvHeader);

        for (int i = 0; i < points.Count; i++)
        {
            CurveFitPointComparison p = points[i];
            builder
                .Append(p.CycleIndex.ToString(CultureInfo.InvariantCulture)).Append(',')
                .Append(p.SegmentType).Append(',')
                .Append(FormatDouble(p.RawTime)).Append(',')
                .Append(FormatDouble(p.NormalizedTime)).Append(',')
                .Append(FormatDouble(p.ExperimentalStrain)).Append(',')
                .Append(FormatDouble(p.ExperimentalStress)).Append(',')
                .Append(FormatDouble(p.CalculatedStress)).Append(',')
                .Append(FormatDouble(p.SignedError)).Append(',')
                .Append(FormatDouble(p.AbsoluteError)).Append(',')
                .Append(FormatNullableDouble(p.PercentageError)).Append(',')
                .AppendLine(FormatDouble(p.PeakNormalizedPercentageError));
        }

        await File.WriteAllTextAsync(csvPath, builder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken).ConfigureAwait(false);
    }

    private static double ComputePercentile(double[] values, double percentile)
    {
        if (values.Length == 0)
            return 0.0;

        double[] sorted = [.. values];
        Array.Sort(sorted);

        double rank = percentile * (sorted.Length - 1);
        int lowerIndex = (int)Math.Floor(rank);
        int upperIndex = (int)Math.Ceiling(rank);
        if (lowerIndex == upperIndex)
            return sorted[lowerIndex];

        double weight = rank - lowerIndex;
        return sorted[lowerIndex] + (weight * (sorted[upperIndex] - sorted[lowerIndex]));
    }

    private static double FindMaxAbsoluteStress(double[] stresses)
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

    private static double CalculateIntegrationTimeStep(double[] timePoints, double timeSpan, double? rampTime)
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

        double maxStep = timeSpan / 150.0;
        if (rampTime is > 0.0)
            maxStep = Math.Min(maxStep, rampTime.Value / 4.0);

        return Math.Max(minPositiveStep, maxStep);
    }

    private static MechanicalParameter CreateInterpolatedParameter(double[] timePoints, double[] values)
    {
        double initialValue = values[0];

        bool hasActiveDerivative = false;
        double activeDerivativeStart = 0.0;
        double activeDerivativeEnd = 0.0;
        for (int i = 1; i < timePoints.Length; i++)
        {
            if (values[i] == values[i - 1])
                continue;

            if (!hasActiveDerivative)
            {
                activeDerivativeStart = timePoints[i - 1];
                hasActiveDerivative = true;
            }

            activeDerivativeEnd = timePoints[i];
        }

        GenericFunction deltaExpression = new(
            null,
            null,
            time =>
            {
                double interpolatedValue = EvaluatePiecewiseLinear(timePoints, values, time);
                return interpolatedValue - initialValue;
            },
            time => EvaluatePiecewiseLinearDerivative(timePoints, values, time, hasActiveDerivative, activeDerivativeStart, activeDerivativeEnd));

        return new MechanicalParameter(initialValue, deltaExpression);
    }

    private static double EvaluatePiecewiseLinear(double[] timePoints, double[] values, double time)
    {
        if (time <= timePoints[0])
            return values[0];

        if (time >= timePoints[^1])
            return values[^1];

        int index = Array.BinarySearch(timePoints, time);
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
        double[] timePoints,
        double[] values,
        double time,
        bool hasActiveDerivative,
        double activeDerivativeStart,
        double activeDerivativeEnd)
    {
        if (!hasActiveDerivative || time < activeDerivativeStart || time > activeDerivativeEnd)
            return 0.0;

        int index = Array.BinarySearch(timePoints, time);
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
