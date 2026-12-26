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
/// <param name="functionFactory">Factory constructing mathematical functions.</param>
/// <param name="functionCurveFitterFactory">Factory resolving <see cref="IFunctionCurveFitter"/> instances by <see cref="MelloSilveiraTools.Mathematics.Models.FunctionType"/>.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
/// <param name="coarseTimeStepScales">Optional coarse-to-fine time-step scale multipliers. When <see langword="null"/>, defaults to the step base values.</param>
public sealed class ModifiedSuperpositionMethodCurveFitterStep(
    ILogger<ModifiedSuperpositionMethodCurveFitterStep> logger,
    IModifiedSuperpositionMethodCalculator mechanicalModelCalculator,
    ICurveFitter curveFitter,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    FunctionFactory functionFactory,
    FunctionCurveFitterFactory functionCurveFitterFactory,
    double targetRSquared,
    double confidenceLevel = 0.95,
    IReadOnlyList<double>? coarseTimeStepScales = null)
    : StrainDependentCurveFitterStepBase(logger, goodnessOfFitCalculator, functionFactory, functionCurveFitterFactory, targetRSquared, confidenceLevel, coarseTimeStepScales)
{
    private static readonly double[] ScalarLowerBounds = [1e-6, -0.95];
    private static readonly double[] ScalarUpperBounds = [1e6, -1e-6];
    private static readonly double[] EndpointModulusLowerBounds = [1e-6, 1e-6, -0.95];
    private static readonly double[] EndpointModulusUpperBounds = [1e6, 1e6, -1e-6];
    private static readonly double[] DualLinearLowerBounds = [1e-6, 1e-6, -0.95, -0.95];
    private static readonly double[] DualLinearUpperBounds = [1e6, 1e6, -1e-6, -1e-6];
    private static readonly double[] ExpModulusLowerBounds = [1e-6, -50.0, -0.95, -0.95];
    private static readonly double[] ExpModulusUpperBounds = [1e6, 50.0, -1e-6, -1e-6];

    /// <inheritdoc />
    protected override string MechanicalModelName => nameof(MechanicalModel.ModifiedSuperpositionMethod);

    /// <inheritdoc />
    protected override LoadResponseRelationship LoadResponseRelationship => LoadResponseRelationship.StressStrain;

    /// <inheritdoc />
    protected override ViscoelasticEffect ViscoelasticEffect => ViscoelasticEffect.Relaxation;

    /// <inheritdoc />
    public override async IAsyncEnumerable<MechanicalModelCurveFitOutput> ExecuteAsync(CurveCycle[] cycles, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (cycles.Length == 0)
            yield break;

        (CurveCycle[] orderedCycles, double[] peakStrains, double minStrain, double maxStrain, CurveSegment[] allOriginalSegments) = PrepareOrderedCycles(cycles);

        RampTimeConsideration consideration = RampTimeConsideration.ConsiderWithViscoelasticEffect;
        if (orderedCycles.Length == 1)
        {
            (MechanicalModelCurveFitOutput singleOutput, _, _, _) = FitSingleCycle(orderedCycles[0], consideration);
            yield return singleOutput;
        }
        else
        {
            double[] modulusValues = new double[orderedCycles.Length];
            double[] rateValues = new double[orderedCycles.Length];
            double? firstCycleMinModulus = null;
            double? firstCycleMinStrain = null;
            int totalIterations = 0;

            for (int i = 0; i < orderedCycles.Length; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                (MechanicalModelCurveFitOutput cycleOutput, double modulus, double rate, double? cycleMinModulus) = FitSingleCycle(orderedCycles[i], consideration);
                yield return cycleOutput;

                modulusValues[i] = modulus;
                rateValues[i] = rate;
                if (i == 0)
                {
                    firstCycleMinModulus = cycleMinModulus;
                    firstCycleMinStrain = orderedCycles[0].MinStrain;
                }

                totalIterations += cycleOutput.Iterations;
            }

            yield return BuildConsolidatedOutput(
                orderedCycles,
                allOriginalSegments,
                peakStrains,
                minStrain,
                maxStrain,
                consideration,
                modulusValues,
                rateValues,
                firstCycleMinModulus,
                firstCycleMinStrain,
                totalIterations);
        }

        await Task.CompletedTask;
    }

    private (MechanicalModelCurveFitOutput Output, double Modulus, double Rate, double? MinModulus) FitSingleCycle(CurveCycle cycle, RampTimeConsideration consideration)
    {
        CurveSegment evaluationSegment = cycle.Combined;
        double rampTime = cycle.RampTime;
        double minStrain = cycle.MinStrain;
        double maxStrain = cycle.PeakStrain;
        double strainSpan = maxStrain - minStrain;
        bool useEndpointModulus = strainSpan > DegenerateStrainSpanTolerance;
        (double initialModulus, double initialRate) = EstimateInitialParameters(evaluationSegment, maxStrain);

        MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> baseInput = CreateModelInput<ModifiedSuperpositionMethodConstitutiveParameters>(
            evaluationSegment,
            consideration,
            rampTime);

        CurveFitInput fitInput = new()
        {
            IndependentVariables = [evaluationSegment.TimePoints],
            DependentVariable = evaluationSegment.ExperimentalStress,
            Calculate = CreateModelEvaluator(
                baseInput,
                parameters => useEndpointModulus
                    ? new ModifiedSuperpositionMethodConstitutiveParameters
                    {
                        InitialYoungModulus = BuildEndpointLinearFunction(parameters[0], parameters[1], minStrain, maxStrain),
                        StressRelaxationRate = new PolynomialFunction([parameters[2]])
                    }
                    : new ModifiedSuperpositionMethodConstitutiveParameters
                    {
                        InitialYoungModulus = new ConstantFunction(parameters[0]),
                        StressRelaxationRate = new PolynomialFunction([parameters[1]])
                    },
                mechanicalModelCalculator.CalculateStress),
            LowerBounds = useEndpointModulus ? EndpointModulusLowerBounds : ScalarLowerBounds,
            UpperBounds = useEndpointModulus ? EndpointModulusUpperBounds : ScalarUpperBounds,
            InitialParameters = useEndpointModulus ? [initialModulus, initialModulus, initialRate] : [initialModulus, initialRate],
            Profile = CurveFitProfile.Automatic,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        CurveFitOutput fitOutput = curveFitter.Fit(fitInput);
        if (fitOutput.GoodnessOfFit.RSquared < TargetRSquared)
        {
            (double altModulus, double altRate) = EstimateInitialParameters(evaluationSegment, maxStrain, cycle.Relaxation);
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

            fitOutput = FitWithAlternativeStarts(
                curveFitter,
                fitInput,
                fitOutput,
                altStarts,
                "Alternative MSM initial start failed; retaining best fit so far.");
        }

        if (useEndpointModulus && fitOutput.GoodnessOfFit.RSquared < TargetRSquared)
        {
            double aMinInit = fitOutput.ConfidenceIntervals[0].Value;
            double aMaxInit = fitOutput.ConfidenceIntervals[1].Value;
            double b0Init = fitOutput.ConfidenceIntervals[2].Value;
            CurveFitInput ratePolishInput = fitInput with
            {
                Calculate = CreateModelEvaluator(
                    baseInput,
                    parameters => new ModifiedSuperpositionMethodConstitutiveParameters
                    {
                        InitialYoungModulus = BuildEndpointLinearFunction(parameters[0], parameters[1], minStrain, maxStrain),
                        StressRelaxationRate = BuildEndpointLinearFunction(parameters[2], parameters[3], minStrain, maxStrain)
                    },
                    mechanicalModelCalculator.CalculateStress),
                LowerBounds = DualLinearLowerBounds,
                UpperBounds = DualLinearUpperBounds,
                InitialParameters = [aMinInit, aMaxInit, b0Init, b0Init],
                MaxIterations = 80,
                Tolerance = 1e-4,
                Profile = CurveFitProfile.Standard
            };

            try
            {
                CurveFitOutput linearRateOutput = curveFitter.Fit(ratePolishInput);
                if (IsBetterRSquared(linearRateOutput.GoodnessOfFit.RSquared, fitOutput.GoodnessOfFit.RSquared))
                {
                    double[] opt = linearRateOutput.OptimizedParameters;
                    PolynomialFunction polishedModulus = BuildEndpointLinearFunction(opt[0], opt[1], minStrain, maxStrain);
                    PolynomialFunction polishedRate = BuildEndpointLinearFunction(opt[2], opt[3], minStrain, maxStrain);

                    double tCritLinear = ResolveStudentTCriticalValue(linearRateOutput.ConfidenceIntervals);
                    ParameterConfidenceInterval[] modulusCis = PropagateEndpointLinearConfidenceIntervals(
                        linearRateOutput.ConfidenceIntervals[0],
                        linearRateOutput.ConfidenceIntervals[1],
                        minStrain,
                        maxStrain,
                        tCritLinear,
                        ConfidenceLevel,
                        0);
                    ParameterConfidenceInterval[] rateCis = PropagateEndpointLinearConfidenceIntervals(
                        linearRateOutput.ConfidenceIntervals[2],
                        linearRateOutput.ConfidenceIntervals[3],
                        minStrain,
                        maxStrain,
                        tCritLinear,
                        ConfidenceLevel,
                        2);

                    List<MechanicalModelParameterConfidenceInterval> linearRateCis =
                    [
                        new($"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_0", modulusCis[0]),
                        new($"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_1", modulusCis[1]),
                        new($"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate)}_0", rateCis[0]),
                        new($"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate)}_1", rateCis[1])
                    ];

                    ModifiedSuperpositionMethodConstitutiveParameters linearRateParams = new()
                    {
                        InitialYoungModulus = polishedModulus,
                        StressRelaxationRate = polishedRate
                    };

                    MechanicalModelCurveFitOutput linearRateResult = CreateCurveFitOutput(
                        cycle.Segments,
                        linearRateCis,
                        linearRateParams,
                        new AcceptedRange(minStrain, maxStrain),
                        consideration,
                        linearRateOutput.GoodnessOfFit.ResidualSumOfSquares,
                        linearRateOutput.GoodnessOfFit.TotalSumOfSquares,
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
                new(nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus), fitOutput.ConfidenceIntervals[0]),
                new(nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate), fitOutput.ConfidenceIntervals[1])
            ];
        }
        else
        {
            ParameterConfidenceInterval aMinCi = fitOutput.ConfidenceIntervals[0];
            ParameterConfidenceInterval aMaxCi = fitOutput.ConfidenceIntervals[1];
            ParameterConfidenceInterval b0Ci = fitOutput.ConfidenceIntervals[2];

            double tCrit = ResolveStudentTCriticalValue(fitOutput.ConfidenceIntervals);
            ParameterConfidenceInterval[] modulusCis = PropagateEndpointLinearConfidenceIntervals(
                aMinCi,
                aMaxCi,
                minStrain,
                maxStrain,
                tCrit,
                ConfidenceLevel,
                0);

            representativeModulus = aMaxCi.Value;
            representativeRate = b0Ci.Value;
            representativeMinModulus = aMinCi.Value;
            constitutiveParameters = new()
            {
                InitialYoungModulus = BuildEndpointLinearFunction(aMinCi.Value, aMaxCi.Value, minStrain, maxStrain),
                StressRelaxationRate = new PolynomialFunction([representativeRate], minStrain, maxStrain)
            };
            labeledConfidenceIntervals =
            [
                new($"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_0", modulusCis[0]),
                new($"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_1", modulusCis[1]),
                new($"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate)}_0", b0Ci)
            ];
        }

        MechanicalModelCurveFitOutput output = CreateCurveFitOutput(
            cycle.Segments,
            labeledConfidenceIntervals,
            constitutiveParameters,
            new AcceptedRange(minStrain, maxStrain),
            consideration,
            fitOutput.GoodnessOfFit.ResidualSumOfSquares,
            fitOutput.GoodnessOfFit.TotalSumOfSquares,
            fitOutput.Iterations);

        return (output, representativeModulus, representativeRate, representativeMinModulus);
    }

    private MechanicalModelCurveFitOutput BuildConsolidatedOutput(
        IReadOnlyList<CurveCycle> cycles,
        IReadOnlyList<CurveSegment> allOriginalSegments,
        double[] peakStrains,
        double minStrain,
        double maxStrain,
        RampTimeConsideration consideration,
        double[] modulusValues,
        double[] rateValues,
        double? firstCycleMinModulus,
        double? firstCycleMinStrain,
        int totalIterations)
    {
        double[] modulusStrains = peakStrains;
        double[] modulusTargets = modulusValues;
        if (firstCycleMinModulus is double aMin0 && firstCycleMinStrain is double epsMin0 && epsMin0 < peakStrains[0] - 1e-6)
        {
            modulusStrains = [epsMin0, .. peakStrains];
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

        GoodnessOfFitMetrics metrics = EvaluateConsolidatedFit(
            mechanicalModelCalculator,
            cycles,
            consolidatedParameters,
            consideration,
            combinedConfidenceIntervals.Count);
        double rSquared = metrics.RSquared;

        int cumulativeIterations = totalIterations + modIterations + rateIterations;

        if (rSquared < TargetRSquared)
        {
            (ModifiedSuperpositionMethodConstitutiveParameters? polishedParams,
             List<MechanicalModelParameterConfidenceInterval>? polishedCis,
             GoodnessOfFitMetrics polishedMetrics,
             double polishedRSquared,
             int polishIterations) = TryPolishConsolidatedFit(
                cycles,
                consideration,
                consolidatedParameters,
                peakStrains,
                minStrain,
                maxStrain,
                rSquared);

            cumulativeIterations += polishIterations;
            if (polishedParams is not null && polishedCis is not null && IsBetterRSquared(polishedRSquared, rSquared))
            {
                consolidatedParameters = polishedParams;
                combinedConfidenceIntervals = polishedCis;
                metrics = polishedMetrics;
            }
        }

        return CreateCurveFitOutput(
            allOriginalSegments,
            combinedConfidenceIntervals,
            consolidatedParameters,
            new AcceptedRange(minStrain, maxStrain),
            consideration,
            metrics.ResidualSumOfSquares,
            metrics.TotalSumOfSquares,
            cumulativeIterations);
    }

    private (ModifiedSuperpositionMethodConstitutiveParameters? Parameters,
             List<MechanicalModelParameterConfidenceInterval>? ConfidenceIntervals,
             GoodnessOfFitMetrics Metrics,
             double RSquared,
             int Iterations) TryPolishConsolidatedFit(
        IReadOnlyList<CurveCycle> cycles,
        RampTimeConsideration consideration,
        ModifiedSuperpositionMethodConstitutiveParameters initialParameters,
        double[] peakStrains,
        double minStrain,
        double maxStrain,
        double baselineRSquared)
    {
        double strainSpan = maxStrain - minStrain;
        if (strainSpan <= DegenerateStrainSpanTolerance)
            return (null, null, default!, baselineRSquared, 0);

        int totalPolishIterations = 0;

        try
        {
            double aMinInit = Math.Clamp(initialParameters.InitialYoungModulus!.Calculate(minStrain), 1e-3, 1e5);
            double aMaxInit = Math.Clamp(initialParameters.InitialYoungModulus.Calculate(maxStrain), 1e-3, 1e5);
            double bMinInit = Math.Clamp(initialParameters.StressRelaxationRate!.Calculate(minStrain), -0.9, -1e-4);
            double bMaxInit = Math.Clamp(initialParameters.StressRelaxationRate.Calculate(maxStrain), -0.9, -1e-4);

            (double[] cycleIndices, double[] timePoints, double[] observedStresses, MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters>[] baseInputs) =
                BuildMultiCycleOptimizationData<ModifiedSuperpositionMethodConstitutiveParameters>(cycles, consideration, maxPointsPerCycle: 130);

            CurveFitInput polishInput = new()
            {
                IndependentVariables = [cycleIndices, timePoints],
                DependentVariable = observedStresses,
                Calculate = CreateMultiCycleModelEvaluator(
                    baseInputs,
                    parameters => new ModifiedSuperpositionMethodConstitutiveParameters
                    {
                        InitialYoungModulus = BuildEndpointLinearFunction(parameters[0], parameters[1], minStrain, maxStrain),
                        StressRelaxationRate = BuildEndpointLinearFunction(parameters[2], parameters[3], minStrain, maxStrain)
                    },
                    mechanicalModelCalculator.CalculateStress),
                InitialParameters = [aMinInit, aMaxInit, bMinInit, bMaxInit],
                LowerBounds = DualLinearLowerBounds,
                UpperBounds = DualLinearUpperBounds,
                MaxIterations = 80,
                Tolerance = 1e-4,
                Profile = CurveFitProfile.Standard,
                TargetRSquared = TargetRSquared,
                ConfidenceLevel = ConfidenceLevel
            };

            ModifiedSuperpositionMethodConstitutiveParameters? bestParams = null;
            List<MechanicalModelParameterConfidenceInterval>? bestCis = null;
            GoodnessOfFitMetrics bestMetrics = default!;
            double bestRSquared = baselineRSquared;

            void TryEvaluateCandidate(
                CurveFitOutput candidateOutput,
                Function modulusFn,
                PolynomialFunction rateFn,
                bool propagateModulusEndpoints)
            {
                if (!IsPositiveAcrossDomain(modulusFn, minStrain, maxStrain, peakStrains)
                    || !IsNegativeAndBoundedAcrossDomain(rateFn, minStrain, maxStrain, peakStrains))
                    return;

                ModifiedSuperpositionMethodConstitutiveParameters candidateParams = new()
                {
                    InitialYoungModulus = modulusFn,
                    StressRelaxationRate = rateFn
                };
                double tCrit = ResolveStudentTCriticalValue(candidateOutput.ConfidenceIntervals);
                ParameterConfidenceInterval[] modulusCis = propagateModulusEndpoints
                    ? PropagateEndpointLinearConfidenceIntervals(candidateOutput.ConfidenceIntervals[0], candidateOutput.ConfidenceIntervals[1], minStrain, maxStrain, tCrit, ConfidenceLevel, 0)
                    : [candidateOutput.ConfidenceIntervals[0], candidateOutput.ConfidenceIntervals[1]];
                ParameterConfidenceInterval[] rateCis = PropagateEndpointLinearConfidenceIntervals(
                    candidateOutput.ConfidenceIntervals[2],
                    candidateOutput.ConfidenceIntervals[3],
                    minStrain,
                    maxStrain,
                    tCrit,
                    ConfidenceLevel,
                    2);

                List<MechanicalModelParameterConfidenceInterval> candidateCis =
                [
                    new($"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_0", modulusCis[0]),
                    new($"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_1", modulusCis[1]),
                    new($"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate)}_0", rateCis[0]),
                    new($"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate)}_1", rateCis[1])
                ];

                GoodnessOfFitMetrics candidateMetrics = EvaluateConsolidatedFit(
                    mechanicalModelCalculator,
                    cycles,
                    candidateParams,
                    consideration,
                    candidateCis.Count);
                double candidateRSquared = candidateMetrics.RSquared;

                if (IsBetterRSquared(candidateRSquared, bestRSquared))
                {
                    bestParams = candidateParams;
                    bestCis = candidateCis;
                    bestMetrics = candidateMetrics;
                    bestRSquared = candidateRSquared;
                }
            }

            CurveFitOutput polishOutput = curveFitter.Fit(polishInput);
            totalPolishIterations += polishOutput.Iterations;
            double[] opt = polishOutput.OptimizedParameters;
            TryEvaluateCandidate(
                polishOutput,
                BuildEndpointLinearFunction(opt[0], opt[1], minStrain, maxStrain),
                BuildEndpointLinearFunction(opt[2], opt[3], minStrain, maxStrain),
                propagateModulusEndpoints: true);

            if (!double.IsFinite(bestRSquared) || bestRSquared < TargetRSquared)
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
                CurveFitInput expPolishInput = polishInput with
                {
                    Calculate = CreateMultiCycleModelEvaluator(
                        baseInputs,
                        parameters => new ModifiedSuperpositionMethodConstitutiveParameters
                        {
                            InitialYoungModulus = new ExponentialFunction([parameters[0], parameters[1]], minStrain, maxStrain),
                            StressRelaxationRate = BuildEndpointLinearFunction(parameters[2], parameters[3], minStrain, maxStrain)
                        },
                        mechanicalModelCalculator.CalculateStress),
                    InitialParameters = [expA0Init, expA1Init, bMinInit, bMaxInit],
                    LowerBounds = ExpModulusLowerBounds,
                    UpperBounds = ExpModulusUpperBounds
                };

                CurveFitOutput expOutput = curveFitter.Fit(expPolishInput);
                totalPolishIterations += expOutput.Iterations;
                double[] expOpt = expOutput.OptimizedParameters;
                TryEvaluateCandidate(
                    expOutput,
                    new ExponentialFunction([expOpt[0], expOpt[1]], minStrain, maxStrain),
                    BuildEndpointLinearFunction(expOpt[2], expOpt[3], minStrain, maxStrain),
                    propagateModulusEndpoints: false);
            }

            if (bestParams is null || bestCis is null)
                return (null, null, default!, baselineRSquared, totalPolishIterations);

            return (bestParams, bestCis, bestMetrics, bestRSquared, totalPolishIterations);
        }
        catch (Exception ex)
        {
            Logger.LogDebug(ex, "Consolidated joint polish did not improve MSM multi-cycle fit; retaining initial consolidated parameters.");
            return (null, null, default!, baselineRSquared, totalPolishIterations);
        }
    }

    private static (double InitialModulus, double InitialRate) EstimateInitialParameters(CurveSegment segment, double maxStrain, CurveSegment? rateSource = null)
    {
        CurveSegment source = rateSource ?? segment;
        ReadOnlySpan<double> sourceTimes = source.TimePoints.Span;
        ReadOnlySpan<double> sourceStress = source.ExperimentalStress.Span;
        ReadOnlySpan<double> segmentStress = segment.ExperimentalStress.Span;
        double peakStrain = Math.Max(maxStrain, 1e-6);
        double firstTime = Math.Max(sourceTimes[0], 1e-3);
        double lastTime = Math.Max(sourceTimes[^1], firstTime * 1.1);
        double peakStress = segmentStress[0];
        for (int i = 1; i < segmentStress.Length; i++)
        {
            if (segmentStress[i] > peakStress)
                peakStress = segmentStress[i];
        }

        peakStress = Math.Max(peakStress, 1e-6);
        double firstStress = Math.Max(sourceStress[0], 1e-6);
        double lastStress = Math.Max(sourceStress[^1], 1e-6);

        double estimatedRate = -0.05;
        if (firstStress > lastStress)
        {
            double logStressRatio = Math.Log(lastStress / firstStress);
            double logTimeRatio = Math.Log(lastTime / firstTime);
            double rawRate = logStressRatio / logTimeRatio;
            estimatedRate = Math.Clamp(rawRate, ScalarLowerBounds[1], -1e-4);
        }

        double refTime = Math.Max(segment.TimePoints.Span[0], 1e-3);
        double powerAtRefTime = Math.Pow(refTime, estimatedRate);
        double rawModulus = (peakStress / peakStrain) / powerAtRefTime;
        double estimatedModulus = Math.Clamp(rawModulus, 1e-3, 1e5);
        return (estimatedModulus, estimatedRate);
    }
}
