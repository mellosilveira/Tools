using MelloSilveiraTools.Mathematics.Factories.Functions;
using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.NonLinear.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.MathematicalFunctions;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Implements <see cref="IMechanicalModelCurveFitterStep"/> for the Modified Superposition Method (MSM) non-linear viscoelastic model.
/// Uses <see cref="RampTimeConsideration.Disregard"/> (excluding <c>t &lt;= Tolerance</c> to avoid power-law kernel singularities)
/// for ramp-only (<c>[Ramp]</c>) and ramp-free segments, and <see cref="RampTimeConsideration.ConsiderWithViscoelasticEffect"/>
/// when combining <see cref="SegmentType.Ramp"/> with subsequent phases, always evaluating the global stress equation.
/// Consolidates strain-dependent modulus <c>A(ε)</c> and relaxation rate <c>B(ε)</c> across multiple strain cycles.
/// </summary>
/// <param name="logger">The logger instance.</param>
/// <param name="mechanicalModelCalculator">The calculator for MSM viscoelastic constitutive equations.</param>
/// <param name="curveFitter">The optimization engine for non-linear regression.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetSegments">Target segment types configured for fitting.</param>
/// <param name="functionFactory">Factory constructing mathematical functions.</param>
/// <param name="functionCurveFitterFactory">Factory resolving <see cref="IFunctionCurveFitter"/> instances by <see cref="FunctionType"/>.</param>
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
    : StrainDependentCurveFitterStepBase(
        logger,
        goodnessOfFitCalculator,
        targetSegments,
        functionFactory,
        functionCurveFitterFactory,
        targetRSquared,
        confidenceLevel)
{
    private static readonly double[] ScalarLowerBounds = [1e-6, -2.0];
    private static readonly double[] ScalarUpperBounds = [1e6, -1e-6];
    private static readonly double[] LinearModulusLowerBounds = [1e-6, -1e6, -2.0];
    private static readonly double[] LinearModulusUpperBounds = [1e6, 1e6, -1e-6];

    /// <inheritdoc />
    protected override string MechanicalModelName => nameof(MechanicalModel.ModifiedSuperpositionMethod);

    /// <inheritdoc />
    protected override LoadResponseRelationship LoadResponseRelationship => LoadResponseRelationship.StressStrain;

    /// <inheritdoc />
    protected override ViscoelasticEffect ViscoelasticEffect => ViscoelasticEffect.Relaxation;

    /// <inheritdoc />
    protected override bool AccumulateCyclesUntilEndOfStream => true;

    /// <inheritdoc />
    protected override IEnumerable<MechanicalModelCurveFitOutput> FitCollectedCycles(IReadOnlyList<CurveSegment[]> cycles, CancellationToken cancellationToken)
    {
        List<PreparedCycle> prepared = [.. cycles
            .Select(PrepareCycleEvaluation)
            .OrderBy(static item => item.RepresentativeStrain)];

        if (prepared.Count == 0)
            yield break;

        if (prepared.Count == 1)
        {
            (MechanicalModelCurveFitOutput singleOutput, _, _) = FitSingleCycle(prepared[0]);
            yield return singleOutput;
            yield break;
        }

        double[] strains = new double[prepared.Count];
        double[] modulusValues = new double[prepared.Count];
        double[] rateValues = new double[prepared.Count];

        double weightedRSquaredSum = 0.0;
        double weightSum = 0.0;
        double rssSum = 0.0;
        int totalIterations = 0;

        for (int i = 0; i < prepared.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            PreparedCycle cycle = prepared[i];
            (MechanicalModelCurveFitOutput cycleOutput, double aValue, double bValue) = FitSingleCycle(cycle);
            yield return cycleOutput;

            strains[i] = cycle.RepresentativeStrain;
            modulusValues[i] = aValue;
            rateValues[i] = bValue;

            int weight = cycle.EvaluationSegment.TimePoints.Length;
            weightedRSquaredSum += cycleOutput.RSquared * weight;
            weightSum += weight;
            rssSum += cycleOutput.GoodnessOfFit.ResidualSumOfSquares;
            totalIterations += cycleOutput.Iterations;
        }

        (Function modulusFn, double modRSquared, double modRss, int modIterations, IReadOnlyList<ParameterConfidenceInterval> modConfidenceIntervals) = FitStrainDependentFunction(strains, modulusValues);
        (PolynomialFunction rateFn, double rateRSquared, double rateRss, int rateIterations, IReadOnlyList<ParameterConfidenceInterval> rateConfidenceIntervals) = FitStrainPolynomial(strains, rateValues);

        double rSquared = ((weightedRSquaredSum / weightSum) + modRSquared + rateRSquared) / 3.0;
        double totalRss = ((rssSum / prepared.Count) + modRss + rateRss) / 3.0;
        totalIterations += modIterations + rateIterations;

        CurveSegment[] allOriginalSegments = [.. prepared.SelectMany(static p => p.OriginalCycle)];
        double minStrain = allOriginalSegments.Min(static s => s.ExperimentalStrain.Min());
        double maxStrain = allOriginalSegments.Max(static s => s.ExperimentalStrain.Max());

        ModifiedSuperpositionMethodConstitutiveParameters consolidatedParameters = new()
        {
            InitialYoungModulus = modulusFn,
            StressRelaxationRate = rateFn
        };

        List<MechanicalModelParameterConfidenceInterval> combinedConfidenceIntervals = [];
        int paramIdx = 0;
        for (int k = 0; k < modConfidenceIntervals.Count; k++)
        {
            ParameterConfidenceInterval ci = modConfidenceIntervals[k];
            combinedConfidenceIntervals.Add(new MechanicalModelParameterConfidenceInterval(ci with { Index = paramIdx++ }, $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_{k}"));
        }

        for (int k = 0; k < rateConfidenceIntervals.Count; k++)
        {
            ParameterConfidenceInterval ci = rateConfidenceIntervals[k];
            combinedConfidenceIntervals.Add(new MechanicalModelParameterConfidenceInterval(ci with { Index = paramIdx++ }, $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate)}_{k}"));
        }

        yield return CreateCurveFitOutput(
            allOriginalSegments,
            consolidatedParameters,
            new AcceptedRange(minStrain, maxStrain),
            prepared[0].Consideration,
            rSquared,
            totalRss,
            totalIterations,
            combinedConfidenceIntervals);
    }

    private static PreparedCycle PrepareCycleEvaluation(CurveSegment[] cycle)
    {
        bool hasRamp = cycle.Any(static s => s.Type is SegmentType.Ramp);
        bool isRampOnly = cycle.Length == 1 && hasRamp;
        RampTimeConsideration consideration = isRampOnly || !hasRamp
            ? RampTimeConsideration.Disregard
            : RampTimeConsideration.ConsiderWithViscoelasticEffect;

        CurveSegment evaluationSegment;
        double? rampTime;

        if (consideration is RampTimeConsideration.Disregard)
        {
            if (cycle.Length == 1 && !hasRamp && cycle[0].TimePoints[0] > MathematicConstants.Tolerance)
            {
                evaluationSegment = FilterPositiveTimePoints(cycle[0]);
            }
            else
            {
                (CurveSegment combined, _) = CombineSegments(cycle);
                evaluationSegment = FilterPositiveTimePoints(combined);
            }

            rampTime = null;
        }
        else
        {
            (evaluationSegment, rampTime) = CombineSegments(cycle);
        }

        double representativeStrain = evaluationSegment.ExperimentalStrain.Max();
        return new(cycle, evaluationSegment, consideration, rampTime, representativeStrain);
    }

    private (MechanicalModelCurveFitOutput Output, double Modulus, double Rate) FitSingleCycle(PreparedCycle cycle)
    {
        return cycle.Consideration is RampTimeConsideration.ConsiderWithViscoelasticEffect
            ? FitHereditaryCycle(cycle)
            : FitScalarCycle(cycle);
    }

    private (MechanicalModelCurveFitOutput Output, double Modulus, double Rate) FitScalarCycle(PreparedCycle cycle)
    {
        double minStrain = cycle.EvaluationSegment.ExperimentalStrain.Min();
        double maxStrain = cycle.EvaluationSegment.ExperimentalStrain.Max();
        (double initialModulus, double initialRate) = EstimateInitialParameters(cycle.EvaluationSegment);

        MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> baseInput = CreateModelInput<ModifiedSuperpositionMethodConstitutiveParameters>(
            cycle.EvaluationSegment,
            RampTimeConsideration.Disregard,
            null);

        CurveFitInput fitInput = new()
        {
            IndependentVariables = [cycle.EvaluationSegment.TimePoints],
            DependentVariable = cycle.EvaluationSegment.ExperimentalStress,
            Calculate = (parameters, xValues) =>
            {
                ModifiedSuperpositionMethodConstitutiveParameters candidate = new()
                {
                    InitialYoungModulus = new ConstantFunction(parameters[0]),
                    StressRelaxationRate = new PolynomialFunction([parameters[1]])
                };
                MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> currentInput = baseInput with { ConstitutiveParameters = candidate };
                return mechanicalModelCalculator.CalculateStress(currentInput, xValues[0]);
            },
            LowerBounds = ScalarLowerBounds,
            UpperBounds = ScalarUpperBounds,
            InitialParameters = [initialModulus, initialRate],
            Profile = CurveFitProfile.Automatic,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        CurveFitOutput fitOutput = curveFitter.Fit(fitInput);
        double fittedModulus = fitOutput.ConfidenceIntervals[0].Value;
        double fittedRate = fitOutput.ConfidenceIntervals[1].Value;

        ModifiedSuperpositionMethodConstitutiveParameters constitutiveParameters = new()
        {
            InitialYoungModulus = new ConstantFunction(fittedModulus, minStrain, maxStrain),
            StressRelaxationRate = new PolynomialFunction([fittedRate], minStrain, maxStrain)
        };

        List<MechanicalModelParameterConfidenceInterval> labeledConfidenceIntervals =
        [
            new(fitOutput.ConfidenceIntervals[0], nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)),
            new(fitOutput.ConfidenceIntervals[1], nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate))
        ];

        MechanicalModelCurveFitOutput output = CreateCurveFitOutput(
            cycle.OriginalCycle,
            constitutiveParameters,
            new AcceptedRange(minStrain, maxStrain),
            RampTimeConsideration.Disregard,
            fitOutput.RSquared,
            fitOutput.ResidualSumOfSquares,
            fitOutput.Iterations,
            labeledConfidenceIntervals,
            sampleCountOverride: cycle.EvaluationSegment.TimePoints.Length);

        return (output, fittedModulus, fittedRate);
    }

    private (MechanicalModelCurveFitOutput Output, double Modulus, double Rate) FitHereditaryCycle(PreparedCycle cycle)
    {
        double minStrain = cycle.EvaluationSegment.ExperimentalStrain.Min();
        double maxStrain = cycle.EvaluationSegment.ExperimentalStrain.Max();
        (double initialModulus, double initialRate) = EstimateInitialParameters(cycle.EvaluationSegment);

        MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> baseInput = CreateModelInput<ModifiedSuperpositionMethodConstitutiveParameters>(
            cycle.EvaluationSegment,
            RampTimeConsideration.ConsiderWithViscoelasticEffect,
            cycle.RampTime);

        CurveFitInput fitInput = new()
        {
            IndependentVariables = [cycle.EvaluationSegment.TimePoints],
            DependentVariable = cycle.EvaluationSegment.ExperimentalStress,
            Calculate = (parameters, xValues) =>
            {
                ModifiedSuperpositionMethodConstitutiveParameters candidate = new()
                {
                    InitialYoungModulus = new PolynomialFunction([parameters[0], parameters[1]]),
                    StressRelaxationRate = new PolynomialFunction([parameters[2]])
                };
                MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> currentInput = baseInput with { ConstitutiveParameters = candidate };
                return mechanicalModelCalculator.CalculateStress(currentInput, xValues[0]);
            },
            LowerBounds = LinearModulusLowerBounds,
            UpperBounds = LinearModulusUpperBounds,
            InitialParameters = [initialModulus, 0.0, initialRate],
            Profile = CurveFitProfile.Automatic,
            ValidateParameters = p => p[0] + p[1] * minStrain > 0.0 && p[0] + p[1] * maxStrain > 0.0,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        CurveFitOutput fitOutput = curveFitter.Fit(fitInput);
        double a0 = fitOutput.ConfidenceIntervals[0].Value;
        double a1 = fitOutput.ConfidenceIntervals[1].Value;
        double b0 = fitOutput.ConfidenceIntervals[2].Value;

        ModifiedSuperpositionMethodConstitutiveParameters constitutiveParameters = new()
        {
            InitialYoungModulus = new PolynomialFunction([a0, a1], minStrain, maxStrain),
            StressRelaxationRate = new PolynomialFunction([b0], minStrain, maxStrain)
        };

        List<MechanicalModelParameterConfidenceInterval> labeledConfidenceIntervals =
        [
            new(fitOutput.ConfidenceIntervals[0], $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_0"),
            new(fitOutput.ConfidenceIntervals[1], $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.InitialYoungModulus)}_1"),
            new(fitOutput.ConfidenceIntervals[2], $"{nameof(ModifiedSuperpositionMethodConstitutiveParameters.StressRelaxationRate)}_0")
        ];

        MechanicalModelCurveFitOutput output = CreateCurveFitOutput(
            cycle.OriginalCycle,
            constitutiveParameters,
            new AcceptedRange(minStrain, maxStrain),
            RampTimeConsideration.ConsiderWithViscoelasticEffect,
            fitOutput.RSquared,
            fitOutput.ResidualSumOfSquares,
            fitOutput.Iterations,
            labeledConfidenceIntervals,
            sampleCountOverride: cycle.EvaluationSegment.TimePoints.Length);

        return (output, a0 + a1 * cycle.RepresentativeStrain, b0);
    }

    private static (double InitialModulus, double InitialRate) EstimateInitialParameters(CurveSegment segment)
    {
        double peakStrain = Math.Max(segment.ExperimentalStrain.Max(), 1e-6);
        double firstTime = Math.Max(segment.TimePoints[0], 1e-3);
        double lastTime = Math.Max(segment.TimePoints[^1], firstTime * 1.1);
        double peakStress = Math.Max(segment.ExperimentalStress.Max(), 1e-6);
        double firstStress = Math.Max(segment.ExperimentalStress[0], 1e-6);
        double lastStress = Math.Max(segment.ExperimentalStress[^1], 1e-6);

        double estimatedRate = firstStress > lastStress
            ? Math.Clamp(Math.Log(lastStress / firstStress) / Math.Log(lastTime / firstTime), -1.5, -1e-4)
            : -0.05;
        double estimatedModulus = Math.Clamp((peakStress / peakStrain) / Math.Pow(firstTime, estimatedRate), 1e-3, 1e5);
        return (estimatedModulus, estimatedRate);
    }

    private readonly record struct PreparedCycle(
        CurveSegment[] OriginalCycle,
        CurveSegment EvaluationSegment,
        RampTimeConsideration Consideration,
        double? RampTime,
        double RepresentativeStrain);
}
