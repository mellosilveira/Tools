using MelloSilveiraTools.Mathematics.Factories.Functions;
using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.NonLinear.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.MathematicalFunctions;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExtensionMethods;
using Microsoft.Extensions.Logging;
using System.Runtime.CompilerServices;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.ModifiedSuperpositionMethod;

/// <summary>
/// Curve fitting pipeline step for the Modified Superposition Method (MSM) non-linear viscoelastic model.
/// Evaluates applicable <see cref="RampTimeConsideration"/> regimes and consolidates strain-dependent
/// modulus <c>A(ε)</c> and relaxation rate <c>B(ε)</c> across multiple strain cycles.
/// </summary>
/// <param name="logger">The logger instance.</param>
/// <param name="mechanicalModelCalculator">The calculator for MSM viscoelastic constitutive equations.</param>
/// <param name="curveFitter">The optimization engine for non-linear regression.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetSegments">Target segment types forming each cycle to consolidate.</param>
/// <param name="functionFactory">Factory constructing mathematical functions.</param>
/// <param name="functionCurveFitterFactory">Factory resolving <see cref="IFunctionCurveFitter"/> instances by <see cref="MelloSilveiraTools.Mathematics.Models.FunctionType"/>.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
public sealed class ModifiedSuperpositionMethodCurveFitterStep(
    ILogger<ModifiedSuperpositionMethodCurveFitterStep> logger,
    IModifiedSuperpositionMethodCalculator mechanicalModelCalculator,
    ICurveFitter curveFitter,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    IReadOnlyList<SegmentType> targetSegments,
    FunctionFactory functionFactory,
    FunctionCurveFitterFactory functionCurveFitterFactory,
    double targetRSquared,
    double confidenceLevel = 0.95)
    : StrainDependentCurveFitterStepBase(logger, goodnessOfFitCalculator, targetSegments, functionFactory, functionCurveFitterFactory, targetRSquared, confidenceLevel)
{
    private static readonly double[] ScalarLowerBounds = [1e-6, -0.95];
    private static readonly double[] ScalarUpperBounds = [1e6, -1e-6];
    private static readonly double[] EndpointModulusLowerBounds = [1e-6, 1e-6, -0.95];
    private static readonly double[] EndpointModulusUpperBounds = [1e6, 1e6, -1e-6];

    /// <inheritdoc />
    protected override string MechanicalModelName => nameof(MechanicalModel.ModifiedSuperpositionMethod);

    /// <inheritdoc />
    protected override LoadResponseRelationship LoadResponseRelationship => LoadResponseRelationship.StressStrain;

    /// <inheritdoc />
    protected override ViscoelasticEffect ViscoelasticEffect => ViscoelasticEffect.Relaxation;

    /// <inheritdoc />
    public override async IAsyncEnumerable<MechanicalModelCurveFitOutput> ExecuteAsync(CurveSegment[] segments, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        List<CurveSegment[]> cycles = ExtractCycles(segments);
        if (cycles.Count == 0)
            yield break;

        CurveSegment[] combinedCycles = [.. cycles.Select(static c => c.Combine())];
        double[] peakStrains = [.. combinedCycles.Select(static s => s.ExperimentalStrain.Max())];
        CurveSegment[] allOriginalSegments = [.. cycles.SelectMany(static c => c)];
        double minStrain = allOriginalSegments.Min(static s => s.ExperimentalStrain.Min());
        double maxStrain = allOriginalSegments.Max(static s => s.ExperimentalStrain.Max());

        RampTimeConsideration consideration = RampTimeConsideration.ConsiderWithViscoelasticEffect;
        if (cycles.Count == 1)
        {
            (MechanicalModelCurveFitOutput singleOutput, _, _, _) = FitSingleCycle(cycles[0], combinedCycles[0], consideration);
            yield return singleOutput;
        }
        else
        {
            double[] modulusValues = new double[cycles.Count];
            double[] rateValues = new double[cycles.Count];
            double? firstCycleMinModulus = null;
            int totalIterations = 0;

            for (int i = 0; i < cycles.Count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                (MechanicalModelCurveFitOutput cycleOutput, double modulus, double rate, double? cycleMinModulus) = FitSingleCycle(cycles[i], combinedCycles[i], consideration);
                yield return cycleOutput;

                modulusValues[i] = modulus;
                rateValues[i] = rate;
                if (i == 0)
                    firstCycleMinModulus = cycleMinModulus;

                totalIterations += cycleOutput.Iterations;
            }

            yield return BuildConsolidatedOutput(
                cycles,
                combinedCycles,
                allOriginalSegments,
                peakStrains,
                minStrain,
                maxStrain,
                consideration,
                modulusValues,
                rateValues,
                firstCycleMinModulus,
                totalIterations);
        }

        await Task.CompletedTask;
    }

    private (MechanicalModelCurveFitOutput Output, double Modulus, double Rate, double? MinModulus) FitSingleCycle(CurveSegment[] cycle, CurveSegment combinedCycle, RampTimeConsideration consideration)
    {
        CurveSegment evaluationSegment = combinedCycle;
        double rampTime = cycle.GetFirstRampTime();
        double minStrain = evaluationSegment.ExperimentalStrain.Min();
        double maxStrain = evaluationSegment.ExperimentalStrain.Max();
        double strainSpan = maxStrain - minStrain;
        bool useEndpointModulus = strainSpan > 1e-12;
        (double initialModulus, double initialRate) = EstimateInitialParameters(evaluationSegment);

        MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> baseInput = CreateModelInput<ModifiedSuperpositionMethodConstitutiveParameters>(
            evaluationSegment,
            consideration,
            rampTime);

        double[]? cachedParams = null;
        MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters>? cachedInput = null;

        CurveFitInput fitInput = new()
        {
            IndependentVariables = [evaluationSegment.TimePoints],
            DependentVariable = evaluationSegment.ExperimentalStress,
            Calculate = (parameters, xValues) =>
            {
                if (cachedInput is null || cachedParams is null || !parameters.AsSpan().SequenceEqual(cachedParams))
                {
                    cachedParams = (double[])parameters.Clone();
                    ModifiedSuperpositionMethodConstitutiveParameters candidate;
                    if (useEndpointModulus)
                    {
                        double aMin = parameters[0];
                        double aMax = parameters[1];
                        double b0 = parameters[2];
                        double a1 = (aMax - aMin) / strainSpan;
                        double a0 = aMin - (a1 * minStrain);
                        candidate = new()
                        {
                            InitialYoungModulus = new PolynomialFunction([a0, a1]),
                            StressRelaxationRate = new PolynomialFunction([b0])
                        };
                    }
                    else
                    {
                        candidate = new()
                        {
                            InitialYoungModulus = new ConstantFunction(parameters[0]),
                            StressRelaxationRate = new PolynomialFunction([parameters[1]])
                        };
                    }

                    cachedInput = baseInput with { ConstitutiveParameters = candidate };
                }

                return mechanicalModelCalculator.CalculateStress(cachedInput, xValues[0]);
            },
            LowerBounds = useEndpointModulus ? EndpointModulusLowerBounds : ScalarLowerBounds,
            UpperBounds = useEndpointModulus ? EndpointModulusUpperBounds : ScalarUpperBounds,
            InitialParameters = useEndpointModulus ? [initialModulus, initialModulus, initialRate] : [initialModulus, initialRate],
            Profile = CurveFitProfile.Automatic,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        CurveFitOutput fitOutput = curveFitter.Fit(fitInput);
        if (fitOutput.RSquared < TargetRSquared)
        {
            (double altModulus, double altRate) = EstimateInitialParametersFromRelaxation(cycle, evaluationSegment);
            double[][] altStarts = useEndpointModulus
                ?
                [
                    [altModulus, altModulus, altRate],
                    [0.5 * initialModulus, 1.5 * initialModulus, -0.15],
                    [1.5 * initialModulus, 0.5 * initialModulus, -0.12]
                ]
                :
                [
                    [altModulus, altRate],
                    [initialModulus, -0.15]
                ];

            foreach (double[] altStart in altStarts)
            {
                if (fitOutput.RSquared >= TargetRSquared)
                    break;

                for (int k = 0; k < altStart.Length; k++)
                    altStart[k] = Math.Clamp(altStart[k], fitInput.LowerBounds[k], fitInput.UpperBounds[k]);

                try
                {
                    CurveFitOutput altOutput = curveFitter.Fit(fitInput with { InitialParameters = altStart });
                    if (altOutput.RSquared > fitOutput.RSquared)
                        fitOutput = altOutput with { Iterations = fitOutput.Iterations + altOutput.Iterations };
                }
                catch (Exception ex)
                {
                    Logger.LogDebug(ex, "Alternative MSM initial start failed; retaining best fit so far.");
                }
            }
        }

        if (useEndpointModulus && fitOutput.RSquared < TargetRSquared)
        {
            double aMinInit = fitOutput.ConfidenceIntervals[0].Value;
            double aMaxInit = fitOutput.ConfidenceIntervals[1].Value;
            double b0Init = fitOutput.ConfidenceIntervals[2].Value;
            CurveFitInput ratePolishInput = new()
            {
                IndependentVariables = [evaluationSegment.TimePoints],
                DependentVariable = evaluationSegment.ExperimentalStress,
                Calculate = (parameters, xValues) =>
                {
                    if (cachedInput is null || cachedParams is null || !parameters.AsSpan().SequenceEqual(cachedParams))
                    {
                        cachedParams = (double[])parameters.Clone();
                        (PolynomialFunction modulus, PolynomialFunction rate) = BuildEndpointLinearFunctions(
                            cachedParams[0],
                            cachedParams[1],
                            cachedParams[2],
                            cachedParams[3],
                            minStrain,
                            maxStrain,
                            strainSpan);
                        ModifiedSuperpositionMethodConstitutiveParameters candidate = new()
                        {
                            InitialYoungModulus = modulus,
                            StressRelaxationRate = rate
                        };
                        cachedInput = baseInput with { ConstitutiveParameters = candidate };
                    }

                    return mechanicalModelCalculator.CalculateStress(cachedInput, xValues[0]);
                },
                LowerBounds = [1e-6, 1e-6, -0.95, -0.95],
                UpperBounds = [1e6, 1e6, -1e-6, -1e-6],
                InitialParameters = [aMinInit, aMaxInit, b0Init, b0Init],
                MaxIterations = 80,
                Tolerance = 1e-4,
                Profile = CurveFitProfile.Standard,
                TargetRSquared = TargetRSquared,
                ConfidenceLevel = ConfidenceLevel
            };

            try
            {
                CurveFitOutput linearRateOutput = curveFitter.Fit(ratePolishInput);
                if (linearRateOutput.RSquared > fitOutput.RSquared)
                {
                    double[] opt = linearRateOutput.OptimizedParameters;
                    (PolynomialFunction polishedModulus, PolynomialFunction polishedRate) = BuildEndpointLinearFunctions(
                        opt[0],
                        opt[1],
                        opt[2],
                        opt[3],
                        minStrain,
                        maxStrain,
                        strainSpan);

                    double tCritLinear = ResolveStudentTCriticalValue(linearRateOutput.ConfidenceIntervals);
                    (ParameterConfidenceInterval a0CiLinear, ParameterConfidenceInterval a1CiLinear) = PropagateEndpointConfidenceIntervals(
                        linearRateOutput.ConfidenceIntervals[0],
                        linearRateOutput.ConfidenceIntervals[1],
                        minStrain,
                        maxStrain,
                        strainSpan,
                        tCritLinear,
                        ConfidenceLevel,
                        0);
                    (ParameterConfidenceInterval b0CiLinear, ParameterConfidenceInterval b1CiLinear) = PropagateEndpointConfidenceIntervals(
                        linearRateOutput.ConfidenceIntervals[2],
                        linearRateOutput.ConfidenceIntervals[3],
                        minStrain,
                        maxStrain,
                        strainSpan,
                        tCritLinear,
                        ConfidenceLevel,
                        2);

                    List<MechanicalModelParameterConfidenceInterval> linearRateCis =
                    [
                        new(a0CiLinear, $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_0"),
                        new(a1CiLinear, $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_1"),
                        new(b0CiLinear, $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate)}_0"),
                        new(b1CiLinear, $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate)}_1")
                    ];

                    ModifiedSuperpositionMethodConstitutiveParameters linearRateParams = new()
                    {
                        InitialYoungModulus = polishedModulus,
                        StressRelaxationRate = polishedRate
                    };

                    MechanicalModelCurveFitOutput linearRateResult = CreateCurveFitOutput(
                        cycle,
                        linearRateCis,
                        linearRateParams,
                        new AcceptedRange(minStrain, maxStrain),
                        consideration,
                        linearRateOutput.RSquared,
                        linearRateOutput.ResidualSumOfSquares,
                        fitOutput.Iterations + linearRateOutput.Iterations);

                    return (linearRateResult, opt[1], opt[3], opt[0]);
                }
            }
            catch (Exception ex)
            {
                Logger.LogDebug(ex, "Linear relaxation-rate fallback did not improve single-cycle MSM fit; retaining constant-rate fit.");
            }
        }

        ModifiedSuperpositionMethodConstitutiveParameters constitutiveParameters;
        List<MechanicalModelParameterConfidenceInterval> labeledConfidenceIntervals;
        double representativeModulus;
        double representativeRate;
        double? representativeMinModulus = null;

        if (!useEndpointModulus)
        {
            representativeModulus = fitOutput.ConfidenceIntervals[0].Value;
            representativeRate = fitOutput.ConfidenceIntervals[1].Value;
            constitutiveParameters = new()
            {
                InitialYoungModulus = new ConstantFunction(representativeModulus, minStrain, maxStrain),
                StressRelaxationRate = new PolynomialFunction([representativeRate], minStrain, maxStrain)
            };
            labeledConfidenceIntervals =
            [
                new(fitOutput.ConfidenceIntervals[0], nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)),
                new(fitOutput.ConfidenceIntervals[1], nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate))
            ];
        }
        else
        {
            ParameterConfidenceInterval aMinCi = fitOutput.ConfidenceIntervals[0];
            ParameterConfidenceInterval aMaxCi = fitOutput.ConfidenceIntervals[1];
            ParameterConfidenceInterval b0Ci = fitOutput.ConfidenceIntervals[2];

            double aMin = aMinCi.Value;
            double aMax = aMaxCi.Value;
            double b0 = b0Ci.Value;
            double a1 = (aMax - aMin) / strainSpan;
            double a0 = aMin - (a1 * minStrain);

            double seMin = aMinCi.StandardError;
            double seMax = aMaxCi.StandardError;
            double seA1 = Math.Sqrt((seMin * seMin) + (seMax * seMax)) / strainSpan;
            double minTerm = (maxStrain / strainSpan) * seMin;
            double maxTerm = (minStrain / strainSpan) * seMax;
            double seA0 = Math.Sqrt((minTerm * minTerm) + (maxTerm * maxTerm));

            double tCrit = ResolveStudentTCriticalValue(fitOutput.ConfidenceIntervals);
            double rawMarginA0 = tCrit * seA0;
            double rawMarginA1 = tCrit * seA1;
            bool isMarginA0Finite = double.IsFinite(rawMarginA0);
            bool isMarginA1Finite = double.IsFinite(rawMarginA1);
            bool isSeA0Finite = double.IsFinite(seA0);
            bool isSeA1Finite = double.IsFinite(seA1);
            double marginA0 = isMarginA0Finite ? rawMarginA0 : 0.0;
            double marginA1 = isMarginA1Finite ? rawMarginA1 : 0.0;

            ParameterConfidenceInterval a0Ci = new(0, a0, a0 - marginA0, a0 + marginA0, isSeA0Finite ? seA0 : 0.0, ConfidenceLevel);
            ParameterConfidenceInterval a1Ci = new(1, a1, a1 - marginA1, a1 + marginA1, isSeA1Finite ? seA1 : 0.0, ConfidenceLevel);

            representativeModulus = aMax;
            representativeRate = b0;
            representativeMinModulus = aMin;
            constitutiveParameters = new()
            {
                InitialYoungModulus = new PolynomialFunction([a0, a1], minStrain, maxStrain),
                StressRelaxationRate = new PolynomialFunction([b0], minStrain, maxStrain)
            };
            labeledConfidenceIntervals =
            [
                new(a0Ci, $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_0"),
                new(a1Ci, $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_1"),
                new(b0Ci, $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate)}_0")
            ];
        }

        MechanicalModelCurveFitOutput output = CreateCurveFitOutput(
            cycle,
            labeledConfidenceIntervals,
            constitutiveParameters,
            new AcceptedRange(minStrain, maxStrain),
            consideration,
            fitOutput.RSquared,
            fitOutput.ResidualSumOfSquares,
            fitOutput.Iterations);

        return (output, representativeModulus, representativeRate, representativeMinModulus);
    }

    private MechanicalModelCurveFitOutput BuildConsolidatedOutput(
        IReadOnlyList<CurveSegment[]> cycles,
        IReadOnlyList<CurveSegment> combinedCycles,
        IReadOnlyList<CurveSegment> allOriginalSegments,
        double[] peakStrains,
        double minStrain,
        double maxStrain,
        RampTimeConsideration consideration,
        double[] modulusValues,
        double[] rateValues,
        double? firstCycleMinModulus,
        int totalIterations)
    {
        double[] modulusStrains = peakStrains;
        double[] modulusTargets = modulusValues;
        if (firstCycleMinModulus is double aMin0 && minStrain < peakStrains[0] - 1e-6)
        {
            modulusStrains = [minStrain, .. peakStrains];
            modulusTargets = [aMin0, .. modulusValues];
        }

        (Function modulusFn, _, _, int modIterations, IReadOnlyList<ParameterConfidenceInterval> modCis) =
            FitStrainDependentFunction(modulusStrains, modulusTargets, minStrain, maxStrain);
        (PolynomialFunction rateFn, _, _, int rateIterations, IReadOnlyList<ParameterConfidenceInterval> rateCis) =
            FitStrainPolynomial(
                peakStrains,
                rateValues,
                minStrain,
                maxStrain,
                fn => IsNegativeAndBoundedAcrossDomain(fn, minStrain, maxStrain, peakStrains));

        ModifiedSuperpositionMethodConstitutiveParameters consolidatedParameters = new()
        {
            InitialYoungModulus = modulusFn,
            StressRelaxationRate = rateFn
        };

        List<MechanicalModelParameterConfidenceInterval> combinedConfidenceIntervals =
        [
            .. CreateIndexedConfidenceIntervals(modCis, nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus), 0),
            .. CreateIndexedConfidenceIntervals(rateCis, nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate), modCis.Count)
        ];

        (GoodnessOfFitMetrics metrics, double rSquared) = EvaluateConsolidatedFit(
            mechanicalModelCalculator,
            cycles,
            combinedCycles,
            consolidatedParameters,
            consideration,
            combinedConfidenceIntervals.Count);

        int cumulativeIterations = totalIterations + modIterations + rateIterations;

        if (rSquared < TargetRSquared)
        {
            (ModifiedSuperpositionMethodConstitutiveParameters? polishedParams,
             List<MechanicalModelParameterConfidenceInterval>? polishedCis,
             GoodnessOfFitMetrics polishedMetrics,
             double polishedRSquared,
             int polishIterations) = TryPolishConsolidatedFit(
                cycles,
                combinedCycles,
                consideration,
                consolidatedParameters,
                peakStrains,
                minStrain,
                maxStrain,
                rSquared);

            if (polishedParams is not null && polishedCis is not null && polishedRSquared > rSquared)
            {
                consolidatedParameters = polishedParams;
                combinedConfidenceIntervals = polishedCis;
                metrics = polishedMetrics;
                rSquared = polishedRSquared;
                cumulativeIterations += polishIterations;
            }
        }

        return CreateCurveFitOutput(
            allOriginalSegments,
            combinedConfidenceIntervals,
            consolidatedParameters,
            new AcceptedRange(minStrain, maxStrain),
            consideration,
            rSquared,
            metrics.ResidualSumOfSquares,
            cumulativeIterations);
    }

    private (ModifiedSuperpositionMethodConstitutiveParameters? Parameters,
             List<MechanicalModelParameterConfidenceInterval>? ConfidenceIntervals,
             GoodnessOfFitMetrics Metrics,
             double RSquared,
             int Iterations) TryPolishConsolidatedFit(
        IReadOnlyList<CurveSegment[]> cycles,
        IReadOnlyList<CurveSegment> combinedCycles,
        RampTimeConsideration consideration,
        ModifiedSuperpositionMethodConstitutiveParameters initialParameters,
        double[] peakStrains,
        double minStrain,
        double maxStrain,
        double baselineRSquared)
    {
        double strainSpan = maxStrain - minStrain;
        if (strainSpan <= 1e-12)
            return (null, null, default!, baselineRSquared, 0);

        try
        {
            double aMinInit = Math.Clamp(initialParameters.InitialYoungModulus!.Calculate(minStrain), 1e-3, 1e5);
            double aMaxInit = Math.Clamp(initialParameters.InitialYoungModulus.Calculate(maxStrain), 1e-3, 1e5);
            double bMinInit = Math.Clamp(initialParameters.StressRelaxationRate!.Calculate(minStrain), -0.9, -1e-4);
            double bMaxInit = Math.Clamp(initialParameters.StressRelaxationRate.Calculate(maxStrain), -0.9, -1e-4);

            (double[] cycleIndices, double[] timePoints, double[] observedStresses, MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters>[] baseInputs) =
                BuildMultiCycleOptimizationData<ModifiedSuperpositionMethodConstitutiveParameters>(cycles, combinedCycles, consideration, maxPointsPerCycle: 130);

            double[]? cachedParams = null;
            MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters>[]? cachedInputs = null;

            CurveFitInput polishInput = new()
            {
                IndependentVariables = [cycleIndices, timePoints],
                DependentVariable = observedStresses,
                Calculate = (parameters, xValues) =>
                {
                    if (cachedInputs is null || cachedParams is null || !parameters.AsSpan().SequenceEqual(cachedParams))
                    {
                        cachedParams = (double[])parameters.Clone();
                        (PolynomialFunction modulus, PolynomialFunction rate) = BuildEndpointLinearFunctions(
                            cachedParams[0],
                            cachedParams[1],
                            cachedParams[2],
                            cachedParams[3],
                            minStrain,
                            maxStrain,
                            strainSpan);
                        ModifiedSuperpositionMethodConstitutiveParameters candidate = new()
                        {
                            InitialYoungModulus = modulus,
                            StressRelaxationRate = rate
                        };

                        cachedInputs = new MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters>[baseInputs.Length];
                        for (int c = 0; c < baseInputs.Length; c++)
                            cachedInputs[c] = baseInputs[c] with { ConstitutiveParameters = candidate };
                    }

                    int cycleIndex = (int)xValues[0];
                    return mechanicalModelCalculator.CalculateStress(cachedInputs[cycleIndex], xValues[1]);
                },
                InitialParameters = [aMinInit, aMaxInit, bMinInit, bMaxInit],
                LowerBounds = [1e-6, 1e-6, -0.95, -0.95],
                UpperBounds = [1e6, 1e6, -1e-6, -1e-6],
                MaxIterations = 80,
                Tolerance = 1e-4,
                Profile = CurveFitProfile.Standard,
                TargetRSquared = TargetRSquared,
                ConfidenceLevel = ConfidenceLevel
            };

            CurveFitOutput polishOutput = curveFitter.Fit(polishInput);
            double[] opt = polishOutput.OptimizedParameters;
            (PolynomialFunction polishedModulus, PolynomialFunction polishedRate) = BuildEndpointLinearFunctions(
                opt[0],
                opt[1],
                opt[2],
                opt[3],
                minStrain,
                maxStrain,
                strainSpan);

            ModifiedSuperpositionMethodConstitutiveParameters? bestParams = null;
            List<MechanicalModelParameterConfidenceInterval>? bestCis = null;
            GoodnessOfFitMetrics bestMetrics = default!;
            double bestRSquared = baselineRSquared;
            int totalPolishIterations = polishOutput.Iterations;

            if (IsPositiveAcrossDomain(polishedModulus, minStrain, maxStrain, peakStrains)
                && IsNegativeAndBoundedAcrossDomain(polishedRate, minStrain, maxStrain, peakStrains))
            {
                ModifiedSuperpositionMethodConstitutiveParameters linearParams = new()
                {
                    InitialYoungModulus = polishedModulus,
                    StressRelaxationRate = polishedRate
                };
                double tCrit = ResolveStudentTCriticalValue(polishOutput.ConfidenceIntervals);
                (ParameterConfidenceInterval a0Ci, ParameterConfidenceInterval a1Ci) = PropagateEndpointConfidenceIntervals(
                    polishOutput.ConfidenceIntervals[0],
                    polishOutput.ConfidenceIntervals[1],
                    minStrain,
                    maxStrain,
                    strainSpan,
                    tCrit,
                    ConfidenceLevel,
                    0);
                (ParameterConfidenceInterval b0Ci, ParameterConfidenceInterval b1Ci) = PropagateEndpointConfidenceIntervals(
                    polishOutput.ConfidenceIntervals[2],
                    polishOutput.ConfidenceIntervals[3],
                    minStrain,
                    maxStrain,
                    strainSpan,
                    tCrit,
                    ConfidenceLevel,
                    2);

                List<MechanicalModelParameterConfidenceInterval> linearCis =
                [
                    new(a0Ci, $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_0"),
                    new(a1Ci, $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_1"),
                    new(b0Ci, $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate)}_0"),
                    new(b1Ci, $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate)}_1")
                ];

                (GoodnessOfFitMetrics linearMetrics, double linearRSquared) = EvaluateConsolidatedFit(
                    mechanicalModelCalculator,
                    cycles,
                    combinedCycles,
                    linearParams,
                    consideration,
                    linearCis.Count);

                if (double.IsFinite(linearRSquared) && linearRSquared > bestRSquared)
                {
                    bestParams = linearParams;
                    bestCis = linearCis;
                    bestMetrics = linearMetrics;
                    bestRSquared = linearRSquared;
                }
            }

            if (bestRSquared < TargetRSquared)
            {
                double expA1Init = 10.0;
                if (aMaxInit > aMinInit)
                {
                    double logModulusRatio = Math.Log(aMaxInit / aMinInit);
                    double rawExpA1 = logModulusRatio / strainSpan;
                    expA1Init = Math.Clamp(rawExpA1, -50.0, 50.0);
                }

                double expAtMin = Math.Exp(expA1Init * minStrain);
                double rawExpA0 = aMinInit / expAtMin;
                double expA0Init = Math.Clamp(rawExpA0, 1e-3, 1e5);
                CurveFitInput expPolishInput = new()
                {
                    IndependentVariables = [cycleIndices, timePoints],
                    DependentVariable = observedStresses,
                    Calculate = (parameters, xValues) =>
                    {
                        if (cachedInputs is null || cachedParams is null || !parameters.AsSpan().SequenceEqual(cachedParams))
                        {
                            cachedParams = (double[])parameters.Clone();
                            ExponentialFunction modulus = new([cachedParams[0], cachedParams[1]], minStrain, maxStrain);
                            double b1 = (cachedParams[3] - cachedParams[2]) / strainSpan;
                            double b0 = cachedParams[2] - (b1 * minStrain);
                            PolynomialFunction rate = new([b0, b1], minStrain, maxStrain);
                            ModifiedSuperpositionMethodConstitutiveParameters candidate = new()
                            {
                                InitialYoungModulus = modulus,
                                StressRelaxationRate = rate
                            };

                            cachedInputs = new MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters>[baseInputs.Length];
                            for (int c = 0; c < baseInputs.Length; c++)
                                cachedInputs[c] = baseInputs[c] with { ConstitutiveParameters = candidate };
                        }

                        int cycleIndex = (int)xValues[0];
                        return mechanicalModelCalculator.CalculateStress(cachedInputs[cycleIndex], xValues[1]);
                    },
                    InitialParameters = [expA0Init, expA1Init, bMinInit, bMaxInit],
                    LowerBounds = [1e-6, -50.0, -0.95, -0.95],
                    UpperBounds = [1e6, 50.0, -1e-6, -1e-6],
                    MaxIterations = 80,
                    Tolerance = 1e-4,
                    Profile = CurveFitProfile.Standard,
                    TargetRSquared = TargetRSquared,
                    ConfidenceLevel = ConfidenceLevel
                };

                CurveFitOutput expOutput = curveFitter.Fit(expPolishInput);
                totalPolishIterations += expOutput.Iterations;
                double[] expOpt = expOutput.OptimizedParameters;
                ExponentialFunction expModulus = new([expOpt[0], expOpt[1]], minStrain, maxStrain);
                double expB1 = (expOpt[3] - expOpt[2]) / strainSpan;
                double expB0 = expOpt[2] - (expB1 * minStrain);
                PolynomialFunction expRate = new([expB0, expB1], minStrain, maxStrain);

                if (IsPositiveAcrossDomain(expModulus, minStrain, maxStrain, peakStrains)
                    && IsNegativeAndBoundedAcrossDomain(expRate, minStrain, maxStrain, peakStrains))
                {
                    ModifiedSuperpositionMethodConstitutiveParameters expParams = new()
                    {
                        InitialYoungModulus = expModulus,
                        StressRelaxationRate = expRate
                    };
                    double expTCrit = ResolveStudentTCriticalValue(expOutput.ConfidenceIntervals);
                    (ParameterConfidenceInterval b0Ci, ParameterConfidenceInterval b1Ci) = PropagateEndpointConfidenceIntervals(
                        expOutput.ConfidenceIntervals[2],
                        expOutput.ConfidenceIntervals[3],
                        minStrain,
                        maxStrain,
                        strainSpan,
                        expTCrit,
                        ConfidenceLevel,
                        2);

                    List<MechanicalModelParameterConfidenceInterval> expCis =
                    [
                        new(expOutput.ConfidenceIntervals[0], $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_0"),
                        new(expOutput.ConfidenceIntervals[1], $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_1"),
                        new(b0Ci, $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate)}_0"),
                        new(b1Ci, $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate)}_1")
                    ];

                    (GoodnessOfFitMetrics expMetrics, double expRSquared) = EvaluateConsolidatedFit(
                        mechanicalModelCalculator,
                        cycles,
                        combinedCycles,
                        expParams,
                        consideration,
                        expCis.Count);

                    if (double.IsFinite(expRSquared) && expRSquared > bestRSquared)
                    {
                        bestParams = expParams;
                        bestCis = expCis;
                        bestMetrics = expMetrics;
                        bestRSquared = expRSquared;
                    }
                }
            }

            if (bestParams is null || bestCis is null)
                return (null, null, default!, baselineRSquared, totalPolishIterations);

            return (bestParams, bestCis, bestMetrics, bestRSquared, totalPolishIterations);
        }
        catch (Exception ex)
        {
            Logger.LogDebug(ex, "Consolidated joint polish did not improve MSM multi-cycle fit; retaining initial consolidated parameters.");
            return (null, null, default!, baselineRSquared, 0);
        }
    }

    private static (PolynomialFunction Modulus, PolynomialFunction Rate) BuildEndpointLinearFunctions(
        double aMin,
        double aMax,
        double bMin,
        double bMax,
        double minStrain,
        double maxStrain,
        double strainSpan)
    {
        double a1 = (aMax - aMin) / strainSpan;
        double a0 = aMin - (a1 * minStrain);
        double b1 = (bMax - bMin) / strainSpan;
        double b0 = bMin - (b1 * minStrain);
        return (
            new PolynomialFunction([a0, a1], minStrain, maxStrain),
            new PolynomialFunction([b0, b1], minStrain, maxStrain));
    }

    private static (ParameterConfidenceInterval InterceptCi, ParameterConfidenceInterval SlopeCi) PropagateEndpointConfidenceIntervals(
        ParameterConfidenceInterval minCi,
        ParameterConfidenceInterval maxCi,
        double minStrain,
        double maxStrain,
        double strainSpan,
        double tCrit,
        double confidenceLevel,
        int baseIndex)
    {
        double slope = (maxCi.Value - minCi.Value) / strainSpan;
        double intercept = minCi.Value - (slope * minStrain);

        double seMin = minCi.StandardError;
        double seMax = maxCi.StandardError;
        double seSlope = Math.Sqrt((seMin * seMin) + (seMax * seMax)) / strainSpan;
        double minTerm = (maxStrain / strainSpan) * seMin;
        double maxTerm = (minStrain / strainSpan) * seMax;
        double seIntercept = Math.Sqrt((minTerm * minTerm) + (maxTerm * maxTerm));

        double rawMarginIntercept = tCrit * seIntercept;
        double rawMarginSlope = tCrit * seSlope;
        bool isMarginInterceptFinite = double.IsFinite(rawMarginIntercept);
        bool isMarginSlopeFinite = double.IsFinite(rawMarginSlope);
        bool isSeInterceptFinite = double.IsFinite(seIntercept);
        bool isSeSlopeFinite = double.IsFinite(seSlope);
        double marginIntercept = isMarginInterceptFinite ? rawMarginIntercept : 0.0;
        double marginSlope = isMarginSlopeFinite ? rawMarginSlope : 0.0;

        ParameterConfidenceInterval interceptCi = new(
            baseIndex,
            intercept,
            intercept - marginIntercept,
            intercept + marginIntercept,
            isSeInterceptFinite ? seIntercept : 0.0,
            confidenceLevel);
        ParameterConfidenceInterval slopeCi = new(
            baseIndex + 1,
            slope,
            slope - marginSlope,
            slope + marginSlope,
            isSeSlopeFinite ? seSlope : 0.0,
            confidenceLevel);

        return (interceptCi, slopeCi);
    }

    private static (double InitialModulus, double InitialRate) EstimateInitialParameters(CurveSegment segment)
    {
        double peakStrain = Math.Max(segment.ExperimentalStrain.Max(), 1e-6);
        double firstTime = Math.Max(segment.TimePoints[0], 1e-3);
        double lastTime = Math.Max(segment.TimePoints[^1], firstTime * 1.1);
        double peakStress = Math.Max(segment.ExperimentalStress.Max(), 1e-6);
        double firstStress = Math.Max(segment.ExperimentalStress[0], 1e-6);
        double lastStress = Math.Max(segment.ExperimentalStress[^1], 1e-6);

        double estimatedRate = -0.05;
        if (firstStress > lastStress)
        {
            double logStressRatio = Math.Log(lastStress / firstStress);
            double logTimeRatio = Math.Log(lastTime / firstTime);
            double rawRate = logStressRatio / logTimeRatio;
            estimatedRate = Math.Clamp(rawRate, -1.5, -1e-4);
        }

        double powerAtFirstTime = Math.Pow(firstTime, estimatedRate);
        double rawModulus = (peakStress / peakStrain) / powerAtFirstTime;
        double estimatedModulus = Math.Clamp(rawModulus, 1e-3, 1e5);
        return (estimatedModulus, estimatedRate);
    }

    private static (double InitialModulus, double InitialRate) EstimateInitialParametersFromRelaxation(CurveSegment[] cycle, CurveSegment segment)
    {
        CurveSegment? relaxationSegment = cycle.FirstOrDefault(static s => s.Type is SegmentType.Relaxation);
        CurveSegment rateSource = relaxationSegment ?? segment;

        double peakStrain = Math.Max(segment.ExperimentalStrain.Max(), 1e-6);
        double firstTime = Math.Max(rateSource.TimePoints[0], 1e-3);
        double lastTime = Math.Max(rateSource.TimePoints[^1], firstTime * 1.1);
        double peakStress = Math.Max(segment.ExperimentalStress.Max(), 1e-6);
        double firstStress = Math.Max(rateSource.ExperimentalStress[0], 1e-6);
        double lastStress = Math.Max(rateSource.ExperimentalStress[^1], 1e-6);

        double estimatedRate = -0.05;
        if (firstStress > lastStress)
        {
            double logStressRatio = Math.Log(lastStress / firstStress);
            double logTimeRatio = Math.Log(lastTime / firstTime);
            double rawRate = logStressRatio / logTimeRatio;
            estimatedRate = Math.Clamp(rawRate, -1.5, -1e-4);
        }

        double refTime = Math.Max(segment.TimePoints[0], 1e-3);
        double powerAtRefTime = Math.Pow(refTime, estimatedRate);
        double rawModulus = (peakStress / peakStrain) / powerAtRefTime;
        double estimatedModulus = Math.Clamp(rawModulus, 1e-3, 1e5);
        return (estimatedModulus, estimatedRate);
    }
}
