using MelloSilveiraTools.Core.Pipelines.Models;
using MelloSilveiraTools.Mathematics.Factories.Functions;
using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.MathematicalFunctions;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using Microsoft.Extensions.Logging;
using System.Diagnostics.CodeAnalysis;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Shared base class for non-linear viscoelastic curve fitter steps whose material parameters vary as functions of strain
/// (such as Schapery Helmholtz functions and Modified Superposition Method modulus/rate functions).
/// </summary>
/// <param name="logger">The logger instance.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="functionFactory">Factory constructing mathematical functions from fitted coefficients.</param>
/// <param name="functionCurveFitterFactory">Factory resolving <see cref="IFunctionCurveFitter"/> instances by <see cref="FunctionType"/>.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
/// <param name="coarseTimeStepScales">Optional coarse-to-fine time-step scale multipliers. When <see langword="null"/>, defaults to the step base values.</param>
public abstract class StrainDependentCurveFitterStepBase(
    ILogger logger,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    FunctionFactory functionFactory,
    FunctionCurveFitterFactory functionCurveFitterFactory,
    double targetRSquared,
    double confidenceLevel = 0.95,
    IReadOnlyList<double>? coarseTimeStepScales = null) : MechanicalModelCurveFitterStepBase(goodnessOfFitCalculator, targetRSquared, confidenceLevel, coarseTimeStepScales), IMultiCycleCurveFitterStep
{
    /// <summary>
    /// Tolerance below which a cycle's strain span is treated as degenerate (constant strain).
    /// </summary>
    protected const double DegenerateStrainSpanTolerance = 1e-12;

    private static readonly double[] LogarithmicLowerBounds = [-1e6, 1e-6];
    private static readonly double[] LogarithmicUpperBounds = [1e6, 1e6];
    private static readonly double[] ExponentialLowerBounds = [1e-6, -100.0];
    private static readonly double[] ExponentialUpperBounds = [1e6, 100.0];

    /// <inheritdoc />
    public abstract IAsyncEnumerable<MechanicalModelCurveFitOutput> ExecuteAsync(CurveCycle[] cycles, CancellationToken cancellationToken = default);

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
        (double minStrain, double maxStrain) = ComputeMinMax(strain);
        return FitStrainDependentFunctionCore(strain, values, minStrain, maxStrain);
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
        (double strainMin, double strainMax) = ComputeMinMax(strain);
        double evalMin = Math.Min(domainMinStrain, strainMin);
        double evalMax = Math.Max(domainMaxStrain, strainMax);
        return FitStrainDependentFunctionCore(strain, values, evalMin, evalMax);
    }

    private (Function Function, double RSquared, double ResidualSumOfSquares, int Iterations, IReadOnlyList<ParameterConfidenceInterval> ConfidenceIntervals) FitStrainDependentFunctionCore(
        double[] strain,
        double[] values,
        double evalMin,
        double evalMax)
    {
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
            Logger.LogDebug("Fitted logarithmic strain-dependent function with R²={RSquared:F4}.", logOutput.GoodnessOfFit.RSquared);
        else
            Logger.LogWarning("It was not possible to fit the strain-dependent variable to a logarithmic function. Result: {@Result}", logarithmicResult);

        SafeResult<CurveFitInput, CurveFitOutput> exponentialResult = functionCurveFitterFactory.Create(FunctionType.Exponential).TryFit(baseInput with
        {
            LowerBounds = ExponentialLowerBounds,
            UpperBounds = ExponentialUpperBounds
        });
        if (TryCollectValidCandidate(exponentialResult, effectiveParameterCount: 2, FunctionType.Exponential, evalMin, evalMax, isPositive, candidates, out CurveFitOutput? expOutput))
            Logger.LogDebug("Fitted exponential strain-dependent function with R²={RSquared:F4}.", expOutput.GoodnessOfFit.RSquared);
        else
            Logger.LogWarning("It was not possible to fit the strain-dependent variable to an exponential function. Result: {@Result}", exponentialResult);

        bool hasTargetCandidate = HasCandidateMeetingTarget(candidates);
        if (!hasTargetCandidate)
        {
            int lowOrderMax = Math.Min(2, strain.Length);
            CollectPolynomialCandidates(baseInput, minParameters: 1, lowOrderMax, evalMin, evalMax, isPositive, candidates);
            hasTargetCandidate = HasCandidateMeetingTarget(candidates);
        }

        if (!hasTargetCandidate && strain.Length >= 3)
            CollectPolynomialCandidates(baseInput, minParameters: 3, strain.Length, evalMin, evalMax, isPositive, candidates);

        if (candidates.Count == 0)
            throw new InvalidOperationException("All mathematical function curve fits failed.");

        (FunctionType bestType, _, CurveFitOutput bestOutput) = SelectBestCandidate(candidates, strain.Length);
        Function fitted = functionFactory.Create(bestType, evalMin, evalMax, bestOutput.OptimizedParameters);
        return (fitted, bestOutput.GoodnessOfFit.RSquared, bestOutput.GoodnessOfFit.ResidualSumOfSquares, bestOutput.Iterations, bestOutput.ConfidenceIntervals);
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
        (double minStrain, double maxStrain) = ComputeMinMax(strain);
        return FitStrainPolynomialCore(strain, values, minStrain, maxStrain, validateDomain: null);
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
        (double strainMin, double strainMax) = ComputeMinMax(strain);
        double evalMin = Math.Min(domainMinStrain, strainMin);
        double evalMax = Math.Max(domainMaxStrain, strainMax);
        return FitStrainPolynomialCore(strain, values, evalMin, evalMax, validateDomain);
    }

    private (PolynomialFunction Function, double RSquared, double ResidualSumOfSquares, int Iterations, IReadOnlyList<ParameterConfidenceInterval> ConfidenceIntervals) FitStrainPolynomialCore(
        double[] strain,
        double[] values,
        double evalMin,
        double evalMax,
        Func<Function, bool>? validateDomain)
    {
        MathematicalCurveFitInput baseInput = CreateStrainFunctionBaseInput(strain, values, numberOfParameters: 1);
        List<(FunctionType Type, int EffectiveParameterCount, CurveFitOutput Output)> candidates = [];

        int lowOrderMax = Math.Min(2, strain.Length);
        CollectPolynomialCandidates(baseInput, minParameters: 1, lowOrderMax, evalMin, evalMax, validateDomain, candidates);

        bool hasTargetCandidate = HasCandidateMeetingTarget(candidates);
        if (!hasTargetCandidate && strain.Length >= 3)
            CollectPolynomialCandidates(baseInput, minParameters: 3, strain.Length, evalMin, evalMax, validateDomain, candidates);

        if (candidates.Count == 0)
            throw new InvalidOperationException("All polynomial function curve fits failed.");

        (_, _, CurveFitOutput bestOutput) = SelectBestCandidate(candidates, strain.Length);
        PolynomialFunction function = new(bestOutput.OptimizedParameters, evalMin, evalMax);
        return (function, bestOutput.GoodnessOfFit.RSquared, bestOutput.GoodnessOfFit.ResidualSumOfSquares, bestOutput.Iterations, bestOutput.ConfidenceIntervals);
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
        => AllProbePointsSatisfy(function, minStrain, maxStrain, sampleStrains, requirePositive: true, minAllowedValue: 0.0);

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
        => AllProbePointsSatisfy(function, minStrain, maxStrain, sampleStrains, requirePositive: false, minAllowedValue);

    private static bool AllProbePointsSatisfy(Function function, double minStrain, double maxStrain, double[] sampleStrains, bool requirePositive, double minAllowedValue)
    {
        static bool IsValid(double value, bool requirePositive, double minAllowedValue)
            => double.IsFinite(value) && (requirePositive ? value > 0.0 : value < 0.0 && value >= minAllowedValue);

        double span = maxStrain - minStrain;
        if (!IsValid(function.Calculate(minStrain), requirePositive, minAllowedValue)
            || !IsValid(function.Calculate(minStrain + (0.25 * span)), requirePositive, minAllowedValue)
            || !IsValid(function.Calculate(minStrain + (0.5 * span)), requirePositive, minAllowedValue)
            || !IsValid(function.Calculate(minStrain + (0.75 * span)), requirePositive, minAllowedValue)
            || !IsValid(function.Calculate(maxStrain), requirePositive, minAllowedValue))
            return false;

        for (int i = 0; i < sampleStrains.Length; i++)
        {
            if (!IsValid(function.Calculate(sampleStrains[i]), requirePositive, minAllowedValue))
                return false;
        }

        return true;
    }

    private static (double Min, double Max) ComputeMinMax(double[] values)
    {
        double min = values[0];
        double max = values[0];
        for (int i = 1; i < values.Length; i++)
        {
            double value = values[i];
            if (value < min)
                min = value;

            if (value > max)
                max = value;
        }

        return (min, max);
    }

    /// <summary>
    /// Copies and sorts <paramref name="cycles"/> by ascending peak strain and extracts peak strains,
    /// global operating strain bounds, and flattened original segments in a single pass.
    /// </summary>
    /// <param name="cycles">Input normalized cycles.</param>
    /// <returns>Ordered cycles, peak strain vector, global min/max strain, and flattened original segments.</returns>
    protected static (CurveCycle[] OrderedCycles, double[] PeakStrains, double MinStrain, double MaxStrain, CurveSegment[] AllSegments) PrepareOrderedCycles(CurveCycle[] cycles)
    {
        CurveCycle[] orderedCycles = new CurveCycle[cycles.Length];
        Array.Copy(cycles, orderedCycles, cycles.Length);
        Array.Sort(orderedCycles, static (a, b) => a.PeakStrain.CompareTo(b.PeakStrain));

        double[] peakStrains = new double[orderedCycles.Length];
        double minStrain = orderedCycles[0].MinStrain;
        double maxStrain = orderedCycles[^1].PeakStrain;
        int totalSegmentCount = 0;

        for (int i = 0; i < orderedCycles.Length; i++)
        {
            CurveCycle cycle = orderedCycles[i];
            peakStrains[i] = cycle.PeakStrain;
            if (cycle.MinStrain < minStrain)
                minStrain = cycle.MinStrain;

            totalSegmentCount += cycle.Segments.Length;
        }

        CurveSegment[] allOriginalSegments = new CurveSegment[totalSegmentCount];
        int segOffset = 0;
        for (int i = 0; i < orderedCycles.Length; i++)
        {
            CurveSegment[] cycleSegments = orderedCycles[i].Segments;
            cycleSegments.CopyTo(allOriginalSegments, segOffset);
            segOffset += cycleSegments.Length;
        }

        return (orderedCycles, peakStrains, minStrain, maxStrain, allOriginalSegments);
    }

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="candidateRSquared"/> is finite and strictly improves upon <paramref name="currentBestRSquared"/>
    /// (treating any non-finite baseline as improvable).
    /// </summary>
    /// <param name="candidateRSquared">Candidate coefficient of determination.</param>
    /// <param name="currentBestRSquared">Current best coefficient of determination.</param>
    /// <returns><see langword="true"/> if the candidate improves on the current best.</returns>
    protected static bool IsBetterRSquared(double candidateRSquared, double currentBestRSquared)
        => double.IsFinite(candidateRSquared) && (!double.IsFinite(currentBestRSquared) || candidateRSquared > currentBestRSquared);

    /// <summary>
    /// Retries <paramref name="curveFitter"/> with clamped <paramref name="alternativeStarts"/> while <see cref="GoodnessOfFitMetrics.RSquared"/>
    /// remains below <see cref="MechanicalModelCurveFitterStepBase.TargetRSquared"/>, preserving the best fit and accumulating iterations across all executed attempts.
    /// </summary>
    /// <param name="curveFitter">Curve fitter used for alternative starts.</param>
    /// <param name="baseInput">Baseline optimization input.</param>
    /// <param name="bestOutput">Initial optimization output.</param>
    /// <param name="alternativeStarts">Alternative initial parameter vectors to test.</param>
    /// <param name="failureMessage">Debug message logged when an alternative start throws.</param>
    /// <returns>The best optimization output with total accumulated iterations.</returns>
    protected CurveFitOutput FitWithAlternativeStarts(
        ICurveFitter curveFitter,
        CurveFitInput baseInput,
        CurveFitOutput bestOutput,
        double[][] alternativeStarts,
        string failureMessage)
    {
        int totalIterations = bestOutput.Iterations;

        foreach (double[] alternativeStart in alternativeStarts)
        {
            double bestRSquared = bestOutput.GoodnessOfFit.RSquared;
            if (double.IsFinite(bestRSquared) && bestRSquared >= TargetRSquared)
                break;

            double[] clampedStart = new double[alternativeStart.Length];
            for (int k = 0; k < alternativeStart.Length; k++)
                clampedStart[k] = Math.Clamp(alternativeStart[k], baseInput.LowerBounds[k], baseInput.UpperBounds[k]);

            try
            {
                CurveFitOutput altOutput = curveFitter.Fit(baseInput with { InitialParameters = clampedStart });
                totalIterations += altOutput.Iterations;
                if (IsBetterRSquared(altOutput.GoodnessOfFit.RSquared, bestRSquared))
                    bestOutput = altOutput;
            }
            catch (Exception ex)
            {
                Logger.LogDebug(ex, "{FailureMessage}", failureMessage);
            }
        }

        return totalIterations == bestOutput.Iterations ? bestOutput : bestOutput with { Iterations = totalIterations };
    }

    /// <summary>
    /// Creates a thread-safe per-fit multi-cycle model evaluator that caches immutable <see cref="MechanicalModelInput{TConstitutiveParameters}"/>
    /// snapshots via lock-free reads for sample points sharing the same parameter vector.
    /// </summary>
    /// <typeparam name="TConstitutiveParameters">The concrete constitutive parameters type.</typeparam>
    /// <param name="baseInputs">Per-cycle template model inputs.</param>
    /// <param name="buildParameters">Factory converting a parameter vector into <typeparamref name="TConstitutiveParameters"/>. Must not retain a reference to the passed array.</param>
    /// <param name="evaluate">Constitutive evaluator taking the cycle input and independent time coordinate.</param>
    /// <returns>A callback compatible with <see cref="CurveFitInput.Calculate"/>.</returns>
    protected static Func<double[], double[], double> CreateMultiCycleModelEvaluator<TConstitutiveParameters>(
        MechanicalModelInput<TConstitutiveParameters>[] baseInputs,
        Func<double[], TConstitutiveParameters> buildParameters,
        Func<MechanicalModelInput<TConstitutiveParameters>, double, double> evaluate)
        where TConstitutiveParameters : ConstitutiveParameters
    {
        Lock cacheLock = new();
        MultiCycleCacheEntry<TConstitutiveParameters>? cacheEntry = null;

        return (parameters, xValues) =>
        {
            int cycleIndex = (int)xValues[0];
            ReadOnlySpan<double> parametersSpan = parameters.AsSpan();
            MultiCycleCacheEntry<TConstitutiveParameters>? snapshot = Volatile.Read(ref cacheEntry);
            if (snapshot is null || !parametersSpan.SequenceEqual(snapshot.Parameters))
            {
                lock (cacheLock)
                {
                    snapshot = cacheEntry;
                    if (snapshot is null || !parametersSpan.SequenceEqual(snapshot.Parameters))
                    {
                        double[] candidateParams = parametersSpan.ToArray();
                        TConstitutiveParameters candidate = buildParameters(candidateParams);
                        MechanicalModelInput<TConstitutiveParameters>[] newInputs = new MechanicalModelInput<TConstitutiveParameters>[baseInputs.Length];
                        for (int c = 0; c < baseInputs.Length; c++)
                            newInputs[c] = baseInputs[c] with { ConstitutiveParameters = candidate };

                        snapshot = new MultiCycleCacheEntry<TConstitutiveParameters>(candidateParams, newInputs);
                        Volatile.Write(ref cacheEntry, snapshot);
                    }
                }
            }

            return evaluate(snapshot.Inputs[cycleIndex], xValues[1]);
        };
    }

    private sealed record MultiCycleCacheEntry<TConstitutiveParameters>(double[] Parameters, MechanicalModelInput<TConstitutiveParameters>[] Inputs)
        where TConstitutiveParameters : ConstitutiveParameters;

    /// <summary>
    /// Builds a linear <see cref="PolynomialFunction"/> passing through <c>(minStrain, vMin)</c> and <c>(maxStrain, vMax)</c>.
    /// </summary>
    /// <param name="vMin">Function value at <paramref name="minStrain"/>.</param>
    /// <param name="vMax">Function value at <paramref name="maxStrain"/>.</param>
    /// <param name="minStrain">Minimum strain bound.</param>
    /// <param name="maxStrain">Maximum strain bound.</param>
    /// <returns>A linear polynomial function on [<paramref name="minStrain"/>, <paramref name="maxStrain"/>].</returns>
    protected static PolynomialFunction BuildEndpointLinearFunction(double vMin, double vMax, double minStrain, double maxStrain)
    {
        double strainSpan = maxStrain - minStrain;
        double a1 = (vMax - vMin) / strainSpan;
        double a0 = vMin - (a1 * minStrain);
        return new PolynomialFunction([a0, a1], minStrain, maxStrain);
    }

    /// <summary>
    /// Propagates standard errors and confidence intervals from endpoint values <c>(vMin, vMax)</c> to linear coefficients <c>(a0, a1)</c>.
    /// </summary>
    /// <param name="minCi">Confidence interval for value at <paramref name="minStrain"/>.</param>
    /// <param name="maxCi">Confidence interval for value at <paramref name="maxStrain"/>.</param>
    /// <param name="minStrain">Minimum strain bound.</param>
    /// <param name="maxStrain">Maximum strain bound.</param>
    /// <param name="tCrit">Student-t critical value.</param>
    /// <param name="confidenceLevel">Confidence level.</param>
    /// <param name="baseIndex">Starting parameter index for <c>a0</c> and <c>a1</c>.</param>
    /// <returns>Confidence intervals for intercept <c>a0</c> and slope <c>a1</c>.</returns>
    protected static ParameterConfidenceInterval[] PropagateEndpointLinearConfidenceIntervals(
        ParameterConfidenceInterval minCi,
        ParameterConfidenceInterval maxCi,
        double minStrain,
        double maxStrain,
        double tCrit,
        double confidenceLevel,
        int baseIndex = 0)
    {
        double strainSpan = maxStrain - minStrain;
        double a1 = (maxCi.Value - minCi.Value) / strainSpan;
        double a0 = minCi.Value - (a1 * minStrain);
        double seMin = minCi.StandardError;
        double seMax = maxCi.StandardError;
        double seA1 = Math.Sqrt((seMin * seMin) + (seMax * seMax)) / strainSpan;
        double minTerm = (maxStrain / strainSpan) * seMin;
        double maxTerm = (minStrain / strainSpan) * seMax;
        double seA0 = Math.Sqrt((minTerm * minTerm) + (maxTerm * maxTerm));
        double rawMarginA0 = tCrit * seA0;
        double rawMarginA1 = tCrit * seA1;
        double marginA0 = double.IsFinite(rawMarginA0) ? rawMarginA0 : 0.0;
        double marginA1 = double.IsFinite(rawMarginA1) ? rawMarginA1 : 0.0;

        return
        [
            new ParameterConfidenceInterval(baseIndex, a0, a0 - marginA0, a0 + marginA0, double.IsFinite(seA0) ? seA0 : 0.0, confidenceLevel),
            new ParameterConfidenceInterval(baseIndex + 1, a1, a1 - marginA1, a1 + marginA1, double.IsFinite(seA1) ? seA1 : 0.0, confidenceLevel)
        ];
    }

    /// <summary>
    /// Simulates predicted stress across all experimental cycles using consolidated constitutive parameters
    /// and computes exact consolidated goodness-of-fit metrics and <c>R²</c>.
    /// </summary>
    /// <typeparam name="TConstitutiveParameters">The constitutive parameter type.</typeparam>
    /// <param name="calculator">The mechanical model calculator.</param>
    /// <param name="cycles">Normalized cycles ordered by ascending peak strain.</param>
    /// <param name="constitutiveParameters">Consolidated constitutive parameters.</param>
    /// <param name="consideration">Ramp-time consideration regime.</param>
    /// <param name="parameterCount">Total parameter count for adjusted metrics.</param>
    /// <returns>The consolidated goodness-of-fit metrics including exact <c>R²</c>, <c>RSS</c>, and <c>TSS</c>.</returns>
    protected GoodnessOfFitMetrics EvaluateConsolidatedFit<TConstitutiveParameters>(
        IMechanicalModelCalculator<TConstitutiveParameters> calculator,
        IReadOnlyList<CurveCycle> cycles,
        TConstitutiveParameters constitutiveParameters,
        RampTimeConsideration consideration,
        int parameterCount)
        where TConstitutiveParameters : ConstitutiveParameters
    {
        int totalPoints = 0;
        for (int c = 0; c < cycles.Count; c++)
            totalPoints += cycles[c].Combined.TimePoints.Length;

        double[] observed = new double[totalPoints];
        double[] predicted = new double[totalPoints];

        int offset = 0;
        for (int c = 0; c < cycles.Count; c++)
        {
            CurveCycle cycle = cycles[c];
            CurveSegment evaluationSegment = cycle.Combined;
            MechanicalModelInput<TConstitutiveParameters> baseInput = CreateModelInput<TConstitutiveParameters>(evaluationSegment, consideration, cycle.RampTime);
            MechanicalModelInput<TConstitutiveParameters> input = baseInput with { ConstitutiveParameters = constitutiveParameters };

            ReadOnlyMemory<double> timePoints = evaluationSegment.TimePoints;
            ReadOnlySpan<double> stressPoints = evaluationSegment.ExperimentalStress.Span;
            int pointCount = timePoints.Length;
            stressPoints.CopyTo(observed.AsSpan(offset, pointCount));

            int currentOffset = offset;
            Parallel.For(0, pointCount, p => predicted[currentOffset + p] = calculator.CalculateStress(input, timePoints.Span[p]));
            offset += pointCount;
        }

        return GoodnessOfFitCalculator.Calculate(observed, predicted, parameterCount);
    }

    /// <summary>
    /// Builds flattened cycle-indexed evaluation arrays and per-cycle base inputs for joint multi-cycle optimization.
    /// </summary>
    /// <typeparam name="TConstitutiveParameters">The constitutive parameter type.</typeparam>
    /// <param name="cycles">Normalized cycles ordered by ascending peak strain.</param>
    /// <param name="consideration">Ramp-time consideration regime.</param>
    /// <param name="maxPointsPerCycle">Maximum representative points sampled per cycle for optimization speed.</param>
    /// <returns>Cycle index vector, normalized time vector, observed stress vector, and per-cycle model input templates.</returns>
    protected (double[] CycleIndices, double[] TimePoints, double[] ObservedStresses, MechanicalModelInput<TConstitutiveParameters>[] BaseInputs)
        BuildMultiCycleOptimizationData<TConstitutiveParameters>(
            IReadOnlyList<CurveCycle> cycles,
            RampTimeConsideration consideration,
            int maxPointsPerCycle = int.MaxValue)
        where TConstitutiveParameters : ConstitutiveParameters
    {
        int totalCapacity = 0;
        for (int c = 0; c < cycles.Count; c++)
            totalCapacity += Math.Min(cycles[c].Combined.TimePoints.Length, maxPointsPerCycle);

        List<double> cycleIndices = new(totalCapacity);
        List<double> timePoints = new(totalCapacity);
        List<double> observedStresses = new(totalCapacity);
        MechanicalModelInput<TConstitutiveParameters>[] baseInputs = new MechanicalModelInput<TConstitutiveParameters>[cycles.Count];

        for (int c = 0; c < cycles.Count; c++)
        {
            CurveCycle cycle = cycles[c];
            CurveSegment evaluationSegment = cycle.Combined;
            baseInputs[c] = CreateModelInput<TConstitutiveParameters>(evaluationSegment, consideration, cycle.RampTime);

            ReadOnlySpan<double> segTimes = evaluationSegment.TimePoints.Span;
            ReadOnlySpan<double> segStress = evaluationSegment.ExperimentalStress.Span;
            int pointCount = segTimes.Length;
            for (int p = 0; p < (pointCount <= maxPointsPerCycle ? pointCount : Math.Min(12, pointCount / 4)); p++)
            {
                cycleIndices.Add(c);
                timePoints.Add(segTimes[p]);
                observedStresses.Add(segStress[p]);
            }

            if (pointCount > maxPointsPerCycle)
            {
                // Preserve leading ramp and trailing transition points densely while striding the plateau.
                int edgeCount = Math.Min(12, pointCount / 4);
                int middleEnd = pointCount - edgeCount;
                int middleBudget = Math.Max(1, maxPointsPerCycle - (2 * edgeCount));
                int middleStride = Math.Max(1, (middleEnd - edgeCount) / middleBudget);

                for (int p = edgeCount; p < middleEnd; p += middleStride)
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
        MechanicalModelParameterConfidenceInterval[] result = new MechanicalModelParameterConfidenceInterval[intervals.Count];
        for (int k = 0; k < intervals.Count; k++)
            result[k] = new MechanicalModelParameterConfidenceInterval($"{prefix}_{k}", intervals[k] with { Index = startIndex + k });

        return result;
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
                if (polynomialOutput.GoodnessOfFit.RSquared >= TargetRSquared)
                    break;
            }
            else
            {
                Logger.LogWarning("It was not possible to fit the polynomial function with {Count} parameters. Result: {@Result}", parameterCount, polynomialResult);
            }
        }
    }

    private bool HasCandidateMeetingTarget(List<(FunctionType Type, int EffectiveParameterCount, CurveFitOutput Output)> candidates)
    {
        for (int i = 0; i < candidates.Count; i++)
        {
            if (candidates[i].Output.GoodnessOfFit.RSquared >= TargetRSquared)
                return true;
        }

        return false;
    }

    private (FunctionType Type, int EffectiveParameterCount, CurveFitOutput Output) SelectBestCandidate(
        List<(FunctionType Type, int EffectiveParameterCount, CurveFitOutput Output)> candidates,
        int sampleCount)
    {
        int bestTargetIndex = -1;
        double bestTargetAdjR2 = double.NegativeInfinity;
        int bestTargetParamCount = int.MaxValue;
        double bestTargetR2 = double.NegativeInfinity;

        int bestFallbackIndex = 0;
        double bestFallbackR2 = candidates[0].Output.GoodnessOfFit.RSquared;

        for (int i = 0; i < candidates.Count; i++)
        {
            (FunctionType _, int paramCount, CurveFitOutput output) = candidates[i];
            double rSquared = output.GoodnessOfFit.RSquared;

            if (rSquared > bestFallbackR2)
            {
                bestFallbackR2 = rSquared;
                bestFallbackIndex = i;
            }

            if (rSquared < TargetRSquared)
                continue;

            double adjR2 = ComputeAdjustedRSquared(output, sampleCount, paramCount);
            if (bestTargetIndex < 0
                || adjR2 > bestTargetAdjR2
                || (adjR2 == bestTargetAdjR2 && paramCount < bestTargetParamCount)
                || (adjR2 == bestTargetAdjR2 && paramCount == bestTargetParamCount && rSquared > bestTargetR2))
            {
                bestTargetIndex = i;
                bestTargetAdjR2 = adjR2;
                bestTargetParamCount = paramCount;
                bestTargetR2 = rSquared;
            }
        }

        return candidates[bestTargetIndex >= 0 ? bestTargetIndex : bestFallbackIndex];
    }

    private double ComputeAdjustedRSquared(CurveFitOutput output, int sampleCount, int effectiveParameterCount)
    {
        if (sampleCount <= effectiveParameterCount)
            return double.NegativeInfinity;

        GoodnessOfFitMetrics metrics = GoodnessOfFitCalculator.CalculateFromResidualSumOfSquares(
            output.GoodnessOfFit.ResidualSumOfSquares,
            output.GoodnessOfFit.TotalSumOfSquares,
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
            && double.IsFinite(candidateOutput.GoodnessOfFit.RSquared)
            && double.IsFinite(candidateOutput.GoodnessOfFit.ResidualSumOfSquares))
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
