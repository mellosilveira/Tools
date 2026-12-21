using MelloSilveiraTools.Core.Pipelines.Models;
using MelloSilveiraTools.Mathematics.Factories.Functions;
using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.MathematicalFunctions;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExtensionMethods;
using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Shared base class for non-linear viscoelastic curve fitter steps whose material parameters vary as functions of strain
/// (such as Schapery Helmholtz functions and Modified Superposition Method modulus/rate functions).
/// </summary>
/// <param name="logger">The logger instance.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetSegments">Target segment types forming each cycle to consolidate.</param>
/// <param name="functionFactory">Factory constructing mathematical functions from fitted coefficients.</param>
/// <param name="functionCurveFitterFactory">Factory resolving <see cref="IFunctionCurveFitter"/> instances by <see cref="FunctionType"/>.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
public abstract class StrainDependentCurveFitterStepBase(
    ILogger logger,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    IReadOnlyList<SegmentType> targetSegments,
    FunctionFactory functionFactory,
    FunctionCurveFitterFactory functionCurveFitterFactory,
    double targetRSquared,
    double confidenceLevel = 0.95) : MechanicalModelCurveFitterStepBase(goodnessOfFitCalculator, targetRSquared, confidenceLevel)
{
    private static readonly double[] LogarithmicLowerBounds = [-1e6, 1e-6];
    private static readonly double[] LogarithmicUpperBounds = [1e6, 1e6];
    private static readonly double[] ExponentialLowerBounds = [1e-6, -100.0];
    private static readonly double[] ExponentialUpperBounds = [1e6, 100.0];

    /// <summary>
    /// Gets the logger instance for diagnostic warnings during candidate fallback selection.
    /// </summary>
    protected ILogger Logger { get; } = logger;

    /// <summary>
    /// Fits the best continuous function (<see cref="FunctionType.Logarithmic"/>, <see cref="FunctionType.Exponential"/>,
    /// or fallback <see cref="FunctionType.Polynomial"/>) representing a strictly positive parameter across the observed strain values.
    /// </summary>
    /// <param name="strain">Independent strain points corresponding to the fitted parameter values.</param>
    /// <param name="values">Dependent parameter values at each strain point.</param>
    /// <returns>The fitted continuous function and its regression statistics.</returns>
    /// <exception cref="InvalidOperationException">Thrown when all candidate curve fits fail or violate positivity.</exception>
    protected (Function Function, double RSquared, double ResidualSumOfSquares, int Iterations, IReadOnlyList<ParameterConfidenceInterval> ConfidenceIntervals) FitStrainDependentFunction(double[] strain, double[] values)
    {
        double minStrain = strain.Min();
        double maxStrain = strain.Max();
        return FitStrainDependentFunction(strain, values, minStrain, maxStrain);
    }

    /// <summary>
    /// Fits the best continuous function (<see cref="FunctionType.Logarithmic"/>, <see cref="FunctionType.Exponential"/>,
    /// or fallback <see cref="FunctionType.Polynomial"/>) representing a strictly positive parameter across
    /// the full operating domain [<paramref name="domainMinStrain"/>, <paramref name="domainMaxStrain"/>].
    /// </summary>
    /// <param name="strain">Independent strain points corresponding to the fitted parameter values.</param>
    /// <param name="values">Dependent parameter values at each strain point.</param>
    /// <param name="domainMinStrain">Minimum operating strain across which positivity must hold.</param>
    /// <param name="domainMaxStrain">Maximum operating strain across which positivity must hold.</param>
    /// <returns>The fitted continuous function and its regression statistics.</returns>
    /// <exception cref="InvalidOperationException">Thrown when all candidate curve fits fail or violate positivity across the strain domain.</exception>
    protected (Function Function, double RSquared, double ResidualSumOfSquares, int Iterations, IReadOnlyList<ParameterConfidenceInterval> ConfidenceIntervals) FitStrainDependentFunction(
        double[] strain,
        double[] values,
        double domainMinStrain,
        double domainMaxStrain)
    {
        double evalMin = Math.Min(domainMinStrain, strain.Min());
        double evalMax = Math.Max(domainMaxStrain, strain.Max());
        Func<Function, bool> isPositive = fn => IsPositiveAcrossDomain(fn, evalMin, evalMax, strain);

        MathematicalCurveFitInput baseInput = CreateStrainFunctionBaseInput(strain, values, numberOfParameters: 1);
        List<(FunctionType Type, int EffectiveParameterCount, CurveFitOutput Output)> candidates = [];

        SafeResult<CurveFitInput, CurveFitOutput> logarithmicResult = functionCurveFitterFactory.Create(FunctionType.Logarithmic).TryFit(baseInput with
        {
            ZeroBased = true,
            LowerBounds = LogarithmicLowerBounds,
            UpperBounds = LogarithmicUpperBounds
        });
        if (TryCollectValidCandidate(logarithmicResult, effectiveParameterCount: 2, FunctionType.Logarithmic, evalMin, evalMax, isPositive, candidates, out CurveFitOutput? logOutput))
            Logger.LogDebug("Fitted logarithmic strain-dependent function with R²={RSquared:F4}.", logOutput.RSquared);
        else
            Logger.LogWarning("It was not possible to fit the strain-dependent variable to a logarithmic function. Result: {@Result}", logarithmicResult);

        SafeResult<CurveFitInput, CurveFitOutput> exponentialResult = functionCurveFitterFactory.Create(FunctionType.Exponential).TryFit(baseInput with
        {
            LowerBounds = ExponentialLowerBounds,
            UpperBounds = ExponentialUpperBounds
        });
        if (TryCollectValidCandidate(exponentialResult, effectiveParameterCount: 2, FunctionType.Exponential, evalMin, evalMax, isPositive, candidates, out CurveFitOutput? expOutput))
            Logger.LogDebug("Fitted exponential strain-dependent function with R²={RSquared:F4}.", expOutput.RSquared);
        else
            Logger.LogWarning("It was not possible to fit the strain-dependent variable to an exponential function. Result: {@Result}", exponentialResult);

        bool hasTargetCandidate = candidates.Any(c => c.Output.RSquared >= TargetRSquared);
        if (!hasTargetCandidate)
        {
            int lowOrderMax = Math.Min(2, strain.Length);
            CollectPolynomialCandidates(baseInput, minParameters: 1, lowOrderMax, evalMin, evalMax, isPositive, candidates);
            hasTargetCandidate = candidates.Any(c => c.Output.RSquared >= TargetRSquared);
        }

        if (!hasTargetCandidate && strain.Length >= 3)
            CollectPolynomialCandidates(baseInput, minParameters: 3, strain.Length, evalMin, evalMax, isPositive, candidates);

        if (candidates.Count == 0)
            throw new InvalidOperationException("All mathematical function curve fits failed.");

        (FunctionType bestType, _, CurveFitOutput bestOutput) = SelectBestCandidate(candidates, strain.Length);
        Function fitted = functionFactory.Create(bestType, evalMin, evalMax, bestOutput.OptimizedParameters);
        return (fitted, bestOutput.RSquared, bestOutput.ResidualSumOfSquares, bestOutput.Iterations, bestOutput.ConfidenceIntervals);
    }

    /// <summary>
    /// Fits a <see cref="PolynomialFunction"/> representing a strain-dependent parameter across multiple strain levels.
    /// </summary>
    /// <param name="strain">Independent strain points corresponding to the fitted parameter values.</param>
    /// <param name="values">Dependent parameter values at each strain point.</param>
    /// <returns>The fitted polynomial function and its regression statistics.</returns>
    /// <exception cref="InvalidOperationException">Thrown when all polynomial curve fits fail.</exception>
    protected (PolynomialFunction Function, double RSquared, double ResidualSumOfSquares, int Iterations, IReadOnlyList<ParameterConfidenceInterval> ConfidenceIntervals) FitStrainPolynomial(double[] strain, double[] values)
    {
        double minStrain = strain.Min();
        double maxStrain = strain.Max();
        return FitStrainPolynomial(strain, values, minStrain, maxStrain, validateDomain: null);
    }

    /// <summary>
    /// Fits a <see cref="PolynomialFunction"/> representing a strain-dependent parameter across
    /// [<paramref name="domainMinStrain"/>, <paramref name="domainMaxStrain"/>] subject to an optional domain predicate.
    /// </summary>
    /// <param name="strain">Independent strain points corresponding to the fitted parameter values.</param>
    /// <param name="values">Dependent parameter values at each strain point.</param>
    /// <param name="domainMinStrain">Minimum operating strain of the consolidated domain.</param>
    /// <param name="domainMaxStrain">Maximum operating strain of the consolidated domain.</param>
    /// <param name="validateDomain">Optional predicate verifying domain admissibility of each candidate polynomial.</param>
    /// <returns>The fitted polynomial function and its regression statistics.</returns>
    /// <exception cref="InvalidOperationException">Thrown when all polynomial curve fits fail or violate <paramref name="validateDomain"/>.</exception>
    protected (PolynomialFunction Function, double RSquared, double ResidualSumOfSquares, int Iterations, IReadOnlyList<ParameterConfidenceInterval> ConfidenceIntervals) FitStrainPolynomial(
        double[] strain,
        double[] values,
        double domainMinStrain,
        double domainMaxStrain,
        Func<Function, bool>? validateDomain)
    {
        double evalMin = Math.Min(domainMinStrain, strain.Min());
        double evalMax = Math.Max(domainMaxStrain, strain.Max());
        MathematicalCurveFitInput baseInput = CreateStrainFunctionBaseInput(strain, values, numberOfParameters: 1);
        List<(FunctionType Type, int EffectiveParameterCount, CurveFitOutput Output)> candidates = [];

        int lowOrderMax = Math.Min(2, strain.Length);
        CollectPolynomialCandidates(baseInput, minParameters: 1, lowOrderMax, evalMin, evalMax, validateDomain, candidates);

        bool hasTargetCandidate = candidates.Any(c => c.Output.RSquared >= TargetRSquared);
        if (!hasTargetCandidate && strain.Length >= 3)
            CollectPolynomialCandidates(baseInput, minParameters: 3, strain.Length, evalMin, evalMax, validateDomain, candidates);

        if (candidates.Count == 0)
            throw new InvalidOperationException("All polynomial function curve fits failed.");

        (_, _, CurveFitOutput bestOutput) = SelectBestCandidate(candidates, strain.Length);
        PolynomialFunction function = new(bestOutput.OptimizedParameters, evalMin, evalMax);
        return (function, bestOutput.RSquared, bestOutput.ResidualSumOfSquares, bestOutput.Iterations, bestOutput.ConfidenceIntervals);
    }

    /// <summary>
    /// Extracts complete chronological cycles matching the configured target segments from an incoming segment stream,
    /// ordered by ascending peak experimental strain.
    /// </summary>
    /// <param name="segments">Chronological segments received by the step.</param>
    /// <returns>The list of matched cycles ordered by ascending peak strain.</returns>
    protected List<CurveSegment[]> ExtractCycles(CurveSegment[] segments)
    {
        List<CurveSegment[]> cycles = [];
        if (targetSegments.Count == 0 || segments.Length == 0)
            return cycles;

        List<CurveSegment> currentCycle = [];
        for (int i = 0; i < segments.Length; i++)
        {
            if (TryAdvanceCycle(segments[i], targetSegments, currentCycle, out CurveSegment[]? completedCycle))
                cycles.Add(completedCycle);
        }

        return [.. cycles.OrderBy(static c => c.Max(static s => s.ExperimentalStrain.Max()))];
    }

    /// <summary>
    /// Checks whether <paramref name="function"/> evaluates to strictly positive finite values across
    /// [<paramref name="minStrain"/>, <paramref name="maxStrain"/>] and all <paramref name="sampleStrains"/>.
    /// </summary>
    /// <param name="function">Candidate strain-dependent function.</param>
    /// <param name="minStrain">Minimum operating strain.</param>
    /// <param name="maxStrain">Maximum operating strain.</param>
    /// <param name="sampleStrains">Observed discrete strain points.</param>
    /// <returns><see langword="true"/> when all evaluated values are finite and strictly positive.</returns>
    protected static bool IsPositiveAcrossDomain(Function function, double minStrain, double maxStrain, double[] sampleStrains)
    {
        double span = maxStrain - minStrain;
        double[] probePoints =
        [
            minStrain,
            minStrain + (0.25 * span),
            minStrain + (0.5 * span),
            minStrain + (0.75 * span),
            maxStrain,
            .. sampleStrains
        ];

        for (int i = 0; i < probePoints.Length; i++)
        {
            double value = function.Calculate(probePoints[i]);
            if (!double.IsFinite(value) || value <= 0.0)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Checks whether <paramref name="function"/> evaluates to strictly negative, bounded finite values across
    /// [<paramref name="minStrain"/>, <paramref name="maxStrain"/>] and all <paramref name="sampleStrains"/>.
    /// </summary>
    /// <param name="function">Candidate strain-dependent relaxation-rate function.</param>
    /// <param name="minStrain">Minimum operating strain.</param>
    /// <param name="maxStrain">Maximum operating strain.</param>
    /// <param name="sampleStrains">Observed discrete strain points.</param>
    /// <param name="minAllowedValue">Lower admissibility bound for the rate value.</param>
    /// <returns><see langword="true"/> when all evaluated values are finite, negative, and &gt;= <paramref name="minAllowedValue"/>.</returns>
    protected static bool IsNegativeAndBoundedAcrossDomain(
        Function function,
        double minStrain,
        double maxStrain,
        double[] sampleStrains,
        double minAllowedValue = -0.95)
    {
        double span = maxStrain - minStrain;
        double[] probePoints =
        [
            minStrain,
            minStrain + (0.25 * span),
            minStrain + (0.5 * span),
            minStrain + (0.75 * span),
            maxStrain,
            .. sampleStrains
        ];

        for (int i = 0; i < probePoints.Length; i++)
        {
            double value = function.Calculate(probePoints[i]);
            if (!double.IsFinite(value) || value >= 0.0 || value < minAllowedValue)
                return false;
        }

        return true;
    }

    /// <summary>
    /// Simulates predicted stress across all experimental cycles using consolidated constitutive parameters
    /// and computes exact consolidated goodness-of-fit metrics and <c>R²</c>.
    /// </summary>
    /// <typeparam name="TConstitutiveParameters">The constitutive parameter type.</typeparam>
    /// <param name="calculator">The mechanical model calculator.</param>
    /// <param name="cycles">Original segment arrays per cycle.</param>
    /// <param name="combinedCycles">Pre-combined zero-based segment per cycle.</param>
    /// <param name="constitutiveParameters">Consolidated constitutive parameters.</param>
    /// <param name="consideration">Ramp-time consideration regime.</param>
    /// <param name="parameterCount">Total parameter count for adjusted metrics.</param>
    /// <returns>The consolidated goodness-of-fit metrics and exact coefficient of determination (<c>R²</c>).</returns>
    protected (GoodnessOfFitMetrics Metrics, double RSquared) EvaluateConsolidatedFit<TConstitutiveParameters>(
        IMechanicalModelCalculator<TConstitutiveParameters> calculator,
        IReadOnlyList<CurveSegment[]> cycles,
        IReadOnlyList<CurveSegment> combinedCycles,
        TConstitutiveParameters constitutiveParameters,
        RampTimeConsideration consideration,
        int parameterCount)
        where TConstitutiveParameters : ConstitutiveParameters
    {
        int totalPoints = 0;
        CurveSegment[] evaluationSegments = new CurveSegment[cycles.Count];
        double[] rampTimes = new double[cycles.Count];
        for (int c = 0; c < cycles.Count; c++)
        {
            CurveSegment evaluationSegment = combinedCycles[c];
            evaluationSegments[c] = evaluationSegment;
            rampTimes[c] = cycles[c].GetFirstRampTime();
            totalPoints += evaluationSegment.TimePoints.Length;
        }

        double[] observed = new double[totalPoints];
        double[] predicted = new double[totalPoints];

        int offset = 0;
        for (int c = 0; c < evaluationSegments.Length; c++)
        {
            CurveSegment evaluationSegment = evaluationSegments[c];
            MechanicalModelInput<TConstitutiveParameters> baseInput = CreateModelInput<TConstitutiveParameters>(evaluationSegment, consideration, rampTimes[c]);
            MechanicalModelInput<TConstitutiveParameters> input = baseInput with { ConstitutiveParameters = constitutiveParameters };

            double[] timePoints = evaluationSegment.TimePoints;
            double[] stressPoints = evaluationSegment.ExperimentalStress;
            int pointCount = timePoints.Length;
            stressPoints.AsSpan().CopyTo(observed.AsSpan(offset, pointCount));

            int currentOffset = offset;
            Parallel.For(0, pointCount, p => predicted[currentOffset + p] = calculator.CalculateStress(input, timePoints[p]));
            offset += pointCount;
        }

        GoodnessOfFitMetrics metrics = GoodnessOfFitCalculator.Calculate(observed, predicted, parameterCount);
        double rSquared = ComputeRSquaredFromRss(observed, metrics.ResidualSumOfSquares);
        return (metrics, rSquared);
    }

    /// <summary>
    /// Builds flattened cycle-indexed evaluation arrays and per-cycle base inputs for joint multi-cycle optimization.
    /// </summary>
    /// <typeparam name="TConstitutiveParameters">The constitutive parameter type.</typeparam>
    /// <param name="cycles">Original segment arrays per cycle.</param>
    /// <param name="combinedCycles">Pre-combined zero-based segment per cycle.</param>
    /// <param name="consideration">Ramp-time consideration regime.</param>
    /// <param name="maxPointsPerCycle">Maximum representative points sampled per cycle for optimization speed.</param>
    /// <returns>Cycle index vector, normalized time vector, observed stress vector, and per-cycle model input templates.</returns>
    protected (double[] CycleIndices, double[] TimePoints, double[] ObservedStresses, MechanicalModelInput<TConstitutiveParameters>[] BaseInputs)
        BuildMultiCycleOptimizationData<TConstitutiveParameters>(
            IReadOnlyList<CurveSegment[]> cycles,
            IReadOnlyList<CurveSegment> combinedCycles,
            RampTimeConsideration consideration,
            int maxPointsPerCycle = int.MaxValue)
        where TConstitutiveParameters : ConstitutiveParameters
    {
        List<double> cycleIndices = [];
        List<double> timePoints = [];
        List<double> observedStresses = [];
        MechanicalModelInput<TConstitutiveParameters>[] baseInputs = new MechanicalModelInput<TConstitutiveParameters>[cycles.Count];

        for (int c = 0; c < cycles.Count; c++)
        {
            CurveSegment evaluationSegment = combinedCycles[c];
            double rampTime = cycles[c].GetFirstRampTime();
            baseInputs[c] = CreateModelInput<TConstitutiveParameters>(evaluationSegment, consideration, rampTime);

            double[] segTimes = evaluationSegment.TimePoints;
            double[] segStress = evaluationSegment.ExperimentalStress;
            int pointCount = segTimes.Length;
            if (pointCount <= maxPointsPerCycle)
            {
                for (int p = 0; p < pointCount; p++)
                {
                    cycleIndices.Add(c);
                    timePoints.Add(segTimes[p]);
                    observedStresses.Add(segStress[p]);
                }
            }
            else
            {
                // Preserve leading ramp and trailing transition points densely while striding the plateau.
                int edgeCount = Math.Min(12, pointCount / 4);
                int middleStart = edgeCount;
                int middleEnd = pointCount - edgeCount;
                int middleBudget = Math.Max(1, maxPointsPerCycle - (2 * edgeCount));
                int middleStride = Math.Max(1, (middleEnd - middleStart) / middleBudget);

                for (int p = 0; p < middleStart; p++)
                {
                    cycleIndices.Add(c);
                    timePoints.Add(segTimes[p]);
                    observedStresses.Add(segStress[p]);
                }

                for (int p = middleStart; p < middleEnd; p += middleStride)
                {
                    cycleIndices.Add(c);
                    timePoints.Add(segTimes[p]);
                    observedStresses.Add(segStress[p]);
                }

                for (int p = middleEnd; p < pointCount; p++)
                {
                    cycleIndices.Add(c);
                    timePoints.Add(segTimes[p]);
                    observedStresses.Add(segStress[p]);
                }
            }
        }

        return ([.. cycleIndices], [.. timePoints], [.. observedStresses], baseInputs);
    }

    private static double ComputeRSquaredFromRss(double[] observed, double residualSumOfSquares)
    {
        double mean = observed.Average();
        double totalSumOfSquares = 0.0;
        for (int i = 0; i < observed.Length; i++)
        {
            double diff = observed[i] - mean;
            totalSumOfSquares += diff * diff;
        }

        if (totalSumOfSquares <= 1e-15)
            return residualSumOfSquares <= 1e-15 ? 1.0 : 0.0;

        return 1.0 - (residualSumOfSquares / totalSumOfSquares);
    }

    /// <summary>
    /// Maps raw parameter confidence intervals into sequentially indexed <see cref="MechanicalModelParameterConfidenceInterval"/> items.
    /// </summary>
    /// <param name="intervals">Raw confidence intervals from function fitting.</param>
    /// <param name="prefix">Base parameter name prefix.</param>
    /// <param name="startIndex">Starting parameter index.</param>
    /// <returns>Labeled parameter confidence intervals.</returns>
    protected static IEnumerable<MechanicalModelParameterConfidenceInterval> CreateIndexedConfidenceIntervals(
        IReadOnlyList<ParameterConfidenceInterval> intervals,
        string prefix,
        int startIndex)
    {
        for (int k = 0; k < intervals.Count; k++)
            yield return new MechanicalModelParameterConfidenceInterval(intervals[k] with { Index = startIndex + k }, $"{prefix}_{k}");
    }

    private MathematicalCurveFitInput CreateStrainFunctionBaseInput(double[] strain, double[] values, int numberOfParameters) => new()
    {
        NumberOfParameters = numberOfParameters,
        IndependentVariable = strain,
        DependentVariable = values,
        Tolerance = MathematicConstants.Tolerance,
        Profile = CurveFitProfile.Automatic,
        TargetRSquared = TargetRSquared,
        ConfidenceLevel = ConfidenceLevel
    };

    private void CollectPolynomialCandidates(
        MathematicalCurveFitInput baseInput,
        int minParameters,
        int maxParameters,
        double evalMin,
        double evalMax,
        Func<Function, bool>? validateDomain,
        List<(FunctionType Type, int EffectiveParameterCount, CurveFitOutput Output)> candidates)
    {
        IFunctionCurveFitter polynomialCurveFitter = functionCurveFitterFactory.Create(FunctionType.Polynomial);

        for (int parameterCount = minParameters; parameterCount <= maxParameters; parameterCount++)
        {
            SafeResult<CurveFitInput, CurveFitOutput> polynomialResult = polynomialCurveFitter.TryFit(baseInput with { NumberOfParameters = parameterCount });
            if (TryCollectValidCandidate(polynomialResult, parameterCount, FunctionType.Polynomial, evalMin, evalMax, validateDomain, candidates, out CurveFitOutput? polynomialOutput))
            {
                if (polynomialOutput.RSquared >= TargetRSquared)
                    break;
            }
            else
            {
                Logger.LogWarning("It was not possible to fit the polynomial function with {Count} parameters. Result: {@Result}", parameterCount, polynomialResult);
            }
        }
    }

    private (FunctionType Type, int EffectiveParameterCount, CurveFitOutput Output) SelectBestCandidate(
        List<(FunctionType Type, int EffectiveParameterCount, CurveFitOutput Output)> candidates,
        int sampleCount)
    {
        List<(FunctionType Type, int EffectiveParameterCount, CurveFitOutput Output)> targetCandidates =
            [.. candidates.Where(c => c.Output.RSquared >= TargetRSquared)];

        if (targetCandidates.Count > 0)
        {
            return targetCandidates
                .OrderByDescending(c => ComputeAdjustedRSquared(c.Output, sampleCount, c.EffectiveParameterCount))
                .ThenBy(static c => c.EffectiveParameterCount)
                .ThenByDescending(static c => c.Output.RSquared)
                .First();
        }

        return candidates.MaxBy(static c => c.Output.RSquared);
    }

    private double ComputeAdjustedRSquared(CurveFitOutput output, int sampleCount, int effectiveParameterCount)
    {
        if (sampleCount <= effectiveParameterCount)
            return double.NegativeInfinity;

        GoodnessOfFitMetrics metrics = GoodnessOfFitCalculator.CalculateFromRSquared(
            output.ResidualSumOfSquares,
            output.RSquared,
            sampleCount,
            effectiveParameterCount);
        double adjustedRSquared = metrics.AdjustedRSquared;
        bool isFinite = double.IsFinite(adjustedRSquared);
        return isFinite ? adjustedRSquared : double.NegativeInfinity;
    }

    private bool TryCollectValidCandidate(
        SafeResult<CurveFitInput, CurveFitOutput> fitResult,
        int effectiveParameterCount,
        FunctionType functionType,
        double evalMin,
        double evalMax,
        Func<Function, bool>? validateDomain,
        List<(FunctionType Type, int EffectiveParameterCount, CurveFitOutput Output)> candidates,
        [NotNullWhen(true)] out CurveFitOutput? output)
    {
        if (fitResult.Success
            && fitResult.Output is { } candidateOutput
            && double.IsFinite(candidateOutput.RSquared)
            && double.IsFinite(candidateOutput.ResidualSumOfSquares))
        {
            if (validateDomain is not null)
            {
                Function candidateFunction = functionFactory.Create(functionType, evalMin, evalMax, candidateOutput.OptimizedParameters);
                bool domainValid = validateDomain(candidateFunction);
                if (!domainValid)
                {
                    output = null;
                    return false;
                }
            }

            output = candidateOutput;
            candidates.Add((functionType, effectiveParameterCount, candidateOutput));
            return true;
        }

        output = null;
        return false;
    }
}
