using MelloSilveiraTools.Mathematics.Factories.Functions;
using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.NonLinear.Schapery;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.Schapery;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.MathematicalFunctions;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Implements <see cref="IMechanicalModelCurveFitterStep"/> for the Schapery non-linear viscoelastic model.
/// Uses <see cref="RampTimeConsideration.Disregard"/> (excluding <c>t &lt;= Tolerance</c> to avoid power-law kernel singularities)
/// for ramp-only (<c>[Ramp]</c>) and ramp-free segments, and <see cref="RampTimeConsideration.ConsiderWithViscoelasticEffect"/>
/// when combining <see cref="SegmentType.Ramp"/> with subsequent phases, always evaluating the global stress equation.
/// Consolidates strain-dependent Helmholtz functions <c>hₑ(ε)</c> and <c>h₂(ε)</c> when multiple strain cycles are provided.
/// </summary>
/// <param name="logger">The logger instance.</param>
/// <param name="mechanicalModelCalculator">The calculator for Schapery viscoelastic constitutive equations.</param>
/// <param name="curveFitter">The optimization engine for non-linear regression.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetSegments">Target segment types configured for fitting.</param>
/// <param name="functionFactory">Factory constructing mathematical functions.</param>
/// <param name="functionCurveFitterFactory">Factory resolving <see cref="IFunctionCurveFitter"/> instances by <see cref="FunctionType"/>.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
public sealed class SchaperyCurveFitterStep(
    ILogger<SchaperyCurveFitterStep> logger,
    ISchaperyModelCalculator mechanicalModelCalculator,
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
    private static readonly double[] LinearLowerBounds = [1e-6, 0.0, 0.0];
    private static readonly double[] LinearUpperBounds = [1e5, 1e3, 10.0];
    private static readonly double[] HereditaryLinearLowerBounds = [1e-6, 1e-6, 1e-4];
    private static readonly double[] HereditaryLinearUpperBounds = [1e5, 1e3, 0.95];
    private static readonly double[] HelmholtzInitialParameters = [1.0, 1.0];
    private static readonly double[] HelmholtzLowerBounds = [0.0, 0.0];
    private static readonly double[] HelmholtzUpperBounds = [1e3, 1e3];
    private static readonly ConstantFunction AnchorHelmholtzFunction = new(1.0);

    /// <inheritdoc />
    protected override string MechanicalModelName => nameof(MechanicalModel.Schapery);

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
            (MechanicalModelCurveFitOutput singleOutput, _) = FitAnchorLinear(prepared[0]);
            yield return singleOutput;
            yield break;
        }

        CurveSegment[] allOriginalSegments = [.. prepared.SelectMany(static p => p.OriginalCycle)];

        for (int i = 0; i < prepared.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            PreparedCycle anchor = prepared[i];
            (MechanicalModelCurveFitOutput anchorOutput, IReadOnlyList<MechanicalModelParameterConfidenceInterval> linearConfidenceIntervals) = FitAnchorLinear(anchor);
            yield return anchorOutput;

            (double Strain, double He, double H2)[] strainAndHelmholtzVariables = new (double Strain, double He, double H2)[prepared.Count];
            double weightedRSquaredSum = anchorOutput.RSquared * anchor.EvaluationSegment.ExperimentalStrain.Length;
            double weightSum = anchor.EvaluationSegment.ExperimentalStrain.Length;
            double rssSum = anchorOutput.GoodnessOfFit.ResidualSumOfSquares;
            int totalIterations = anchorOutput.Iterations;

            for (int j = 0; j < prepared.Count; j++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                PreparedCycle current = prepared[j];
                if (j == i)
                {
                    strainAndHelmholtzVariables[j] = (current.RepresentativeStrain, 1.0, 1.0);
                    continue;
                }

                (MechanicalModelCurveFitOutput remainingOutput, double he, double h2) = FitRemainingHelmholtz(current, linearConfidenceIntervals);
                yield return remainingOutput;

                strainAndHelmholtzVariables[j] = (current.RepresentativeStrain, he, h2);
                weightedRSquaredSum += remainingOutput.RSquared * current.EvaluationSegment.ExperimentalStrain.Length;
                weightSum += current.EvaluationSegment.ExperimentalStrain.Length;
                rssSum += remainingOutput.GoodnessOfFit.ResidualSumOfSquares;
                totalIterations += remainingOutput.Iterations;
            }

            double rSquared = weightedRSquaredSum / weightSum;
            double totalRss = rssSum / prepared.Count;

            yield return BuildConsolidatedOutput(
                allOriginalSegments,
                prepared[0].Consideration,
                linearConfidenceIntervals,
                strainAndHelmholtzVariables,
                rSquared,
                totalRss,
                totalIterations);
        }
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

    private (MechanicalModelCurveFitOutput Output, IReadOnlyList<MechanicalModelParameterConfidenceInterval> LinearParameters) FitAnchorLinear(PreparedCycle cycle)
    {
        double initialStrain = cycle.EvaluationSegment.ExperimentalStrain.Min();
        double finalStrain = cycle.EvaluationSegment.ExperimentalStrain.Max();
        double referenceStrain = Math.Max(finalStrain, 1e-6);
        double finalStress = cycle.EvaluationSegment.ExperimentalStress[^1];
        double initialGe = Math.Clamp(Math.Round(finalStress / referenceStrain, 2), 1e-3, 1e4);

        bool useHereditaryBounds = cycle.Consideration is RampTimeConsideration.ConsiderWithViscoelasticEffect;
        MechanicalModelInput<SchaperyConstitutiveParameters> baseInput = CreateModelInput<SchaperyConstitutiveParameters>(
            cycle.EvaluationSegment,
            cycle.Consideration,
            cycle.RampTime);

        CurveFitInput anchorInput = new()
        {
            IndependentVariables = [cycle.EvaluationSegment.TimePoints],
            DependentVariable = cycle.EvaluationSegment.ExperimentalStress,
            Calculate = (parameters, xValues) =>
            {
                SchaperyConstitutiveParameters constitutiveParameters = new()
                {
                    Ge = parameters[0],
                    TransientRelaxationFunction = new PowerLaw([parameters[1], parameters[2]]),
                    He = AnchorHelmholtzFunction,
                    H1 = AnchorHelmholtzFunction,
                    H2 = AnchorHelmholtzFunction,
                };
                MechanicalModelInput<SchaperyConstitutiveParameters> currentInput = baseInput with { ConstitutiveParameters = constitutiveParameters };
                return mechanicalModelCalculator.CalculateStress(currentInput, xValues[0]);
            },
            InitialParameters = [initialGe, 0.1, 0.05],
            LowerBounds = useHereditaryBounds ? HereditaryLinearLowerBounds : LinearLowerBounds,
            UpperBounds = useHereditaryBounds ? HereditaryLinearUpperBounds : LinearUpperBounds,
            Profile = CurveFitProfile.Automatic,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        CurveFitOutput anchorOutput = curveFitter.Fit(anchorInput);
        SchaperyConstitutiveParameters anchorParameters = new()
        {
            Ge = anchorOutput.ConfidenceIntervals[0].Value,
            TransientRelaxationFunction = new PowerLaw([anchorOutput.ConfidenceIntervals[1].Value, anchorOutput.ConfidenceIntervals[2].Value], initialStrain, finalStrain),
            He = new ConstantFunction(1.0, initialStrain, finalStrain),
            H1 = new ConstantFunction(1.0, initialStrain, finalStrain),
            H2 = new ConstantFunction(1.0, initialStrain, finalStrain),
        };

        List<MechanicalModelParameterConfidenceInterval> labeledLinearConfidenceIntervals =
        [
            new(anchorOutput.ConfidenceIntervals[0], nameof(SchaperyConstitutiveParameters.Ge)),
            new(anchorOutput.ConfidenceIntervals[1], $"{nameof(SchaperyConstitutiveParameters.TransientRelaxationFunction)}_C"),
            new(anchorOutput.ConfidenceIntervals[2], $"{nameof(SchaperyConstitutiveParameters.TransientRelaxationFunction)}_n")
        ];

        MechanicalModelCurveFitOutput output = CreateCurveFitOutput(
            cycle.OriginalCycle,
            anchorParameters,
            new AcceptedRange(initialStrain, finalStrain),
            cycle.Consideration,
            anchorOutput.RSquared,
            anchorOutput.ResidualSumOfSquares,
            anchorOutput.Iterations,
            labeledLinearConfidenceIntervals,
            sampleCountOverride: cycle.EvaluationSegment.TimePoints.Length);

        return (output, labeledLinearConfidenceIntervals);
    }

    private (MechanicalModelCurveFitOutput Output, double He, double H2) FitRemainingHelmholtz(
        PreparedCycle cycle,
        IReadOnlyList<MechanicalModelParameterConfidenceInterval> linearConfidenceIntervals)
    {
        PowerLaw transientRelaxationFunction = new([linearConfidenceIntervals[1].Value, linearConfidenceIntervals[2].Value]);
        MechanicalModelInput<SchaperyConstitutiveParameters> baseInput = CreateModelInput<SchaperyConstitutiveParameters>(
            cycle.EvaluationSegment,
            cycle.Consideration,
            cycle.RampTime);

        CurveFitInput segmentInput = new()
        {
            IndependentVariables = [cycle.EvaluationSegment.TimePoints],
            DependentVariable = cycle.EvaluationSegment.ExperimentalStress,
            Calculate = (parameters, xValues) =>
            {
                SchaperyConstitutiveParameters constitutiveParameters = new()
                {
                    Ge = linearConfidenceIntervals[0].Value,
                    TransientRelaxationFunction = transientRelaxationFunction,
                    He = new ConstantFunction(parameters[0]),
                    H1 = AnchorHelmholtzFunction,
                    H2 = new ConstantFunction(parameters[1]),
                };
                MechanicalModelInput<SchaperyConstitutiveParameters> currentInput = baseInput with { ConstitutiveParameters = constitutiveParameters };
                return mechanicalModelCalculator.CalculateStress(currentInput, xValues[0]);
            },
            InitialParameters = HelmholtzInitialParameters,
            LowerBounds = HelmholtzLowerBounds,
            UpperBounds = HelmholtzUpperBounds,
            Profile = CurveFitProfile.Automatic,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        CurveFitOutput segmentOutput = curveFitter.Fit(segmentInput);
        double he = segmentOutput.ConfidenceIntervals[0].Value;
        double h2 = segmentOutput.ConfidenceIntervals[1].Value;

        double initialAcceptedStrain = cycle.EvaluationSegment.ExperimentalStrain.Min();
        double finalAcceptedStrain = cycle.EvaluationSegment.ExperimentalStrain.Max();
        SchaperyConstitutiveParameters constitutiveParameters = new()
        {
            Ge = linearConfidenceIntervals[0].Value,
            TransientRelaxationFunction = new PowerLaw([linearConfidenceIntervals[1].Value, linearConfidenceIntervals[2].Value], initialAcceptedStrain, finalAcceptedStrain),
            He = new ConstantFunction(he, initialAcceptedStrain, finalAcceptedStrain),
            H1 = new ConstantFunction(1.0, initialAcceptedStrain, finalAcceptedStrain),
            H2 = new ConstantFunction(h2, initialAcceptedStrain, finalAcceptedStrain),
        };

        List<MechanicalModelParameterConfidenceInterval> labeledSegmentConfidenceIntervals =
        [
            new(segmentOutput.ConfidenceIntervals[0], nameof(SchaperyConstitutiveParameters.He)),
            new(segmentOutput.ConfidenceIntervals[1], nameof(SchaperyConstitutiveParameters.H2))
        ];

        MechanicalModelCurveFitOutput output = CreateCurveFitOutput(
            cycle.OriginalCycle,
            constitutiveParameters,
            new AcceptedRange(initialAcceptedStrain, finalAcceptedStrain),
            cycle.Consideration,
            segmentOutput.RSquared,
            segmentOutput.ResidualSumOfSquares,
            segmentOutput.Iterations,
            labeledSegmentConfidenceIntervals,
            sampleCountOverride: cycle.EvaluationSegment.TimePoints.Length);

        return (output, he, h2);
    }

    private MechanicalModelCurveFitOutput BuildConsolidatedOutput(
        IReadOnlyList<CurveSegment> allSegments,
        RampTimeConsideration rampTimeConsideration,
        IReadOnlyList<MechanicalModelParameterConfidenceInterval> linearConfidenceIntervals,
        (double Strain, double He, double H2)[] strainAndHelmholtzVariables,
        double rSquared,
        double totalRss,
        int totalIterations)
    {
        double[] strains = new double[strainAndHelmholtzVariables.Length];
        double[] hePoints = new double[strainAndHelmholtzVariables.Length];
        double[] h2Points = new double[strainAndHelmholtzVariables.Length];

        for (int i = 0; i < strainAndHelmholtzVariables.Length; i++)
        {
            strains[i] = strainAndHelmholtzVariables[i].Strain;
            hePoints[i] = strainAndHelmholtzVariables[i].He;
            h2Points[i] = strainAndHelmholtzVariables[i].H2;
        }

        (Function Function, double RSquared, double ResidualSumOfSquares, int Iterations, IReadOnlyList<ParameterConfidenceInterval> ConfidenceIntervals) heResult = FitStrainDependentFunction(strains, hePoints);
        (Function Function, double RSquared, double ResidualSumOfSquares, int Iterations, IReadOnlyList<ParameterConfidenceInterval> ConfidenceIntervals) h2Result = FitStrainDependentFunction(strains, h2Points);

        rSquared = (rSquared + heResult.RSquared + h2Result.RSquared) / 3.0;
        totalRss = (totalRss + heResult.ResidualSumOfSquares + h2Result.ResidualSumOfSquares) / 3.0;
        totalIterations += heResult.Iterations + h2Result.Iterations;

        double initialAcceptedStrain = allSegments.Min(static s => s.ExperimentalStrain.Min());
        double finalAcceptedStrain = allSegments.Max(static s => s.ExperimentalStrain.Max());
        SchaperyConstitutiveParameters constitutiveParameters = new()
        {
            Ge = linearConfidenceIntervals[0].Value,
            TransientRelaxationFunction = new PowerLaw([linearConfidenceIntervals[1].Value, linearConfidenceIntervals[2].Value], initialAcceptedStrain, finalAcceptedStrain),
            He = heResult.Function,
            H1 = new ConstantFunction(1.0, initialAcceptedStrain, finalAcceptedStrain),
            H2 = h2Result.Function
        };

        List<MechanicalModelParameterConfidenceInterval> combinedConfidenceIntervals = [];
        int index = 0;
        for (int k = 0; k < linearConfidenceIntervals.Count; k++)
        {
            MechanicalModelParameterConfidenceInterval ci = linearConfidenceIntervals[k];
            combinedConfidenceIntervals.Add(ci with { Index = index++ });
        }

        for (int k = 0; k < heResult.ConfidenceIntervals.Count; k++)
        {
            ParameterConfidenceInterval ci = heResult.ConfidenceIntervals[k];
            combinedConfidenceIntervals.Add(new MechanicalModelParameterConfidenceInterval(ci with { Index = index++ }, $"{nameof(SchaperyConstitutiveParameters.He)}_{k}"));
        }

        for (int k = 0; k < h2Result.ConfidenceIntervals.Count; k++)
        {
            ParameterConfidenceInterval ci = h2Result.ConfidenceIntervals[k];
            combinedConfidenceIntervals.Add(new MechanicalModelParameterConfidenceInterval(ci with { Index = index++ }, $"{nameof(SchaperyConstitutiveParameters.H2)}_{k}"));
        }

        return CreateCurveFitOutput(
            allSegments,
            constitutiveParameters,
            new AcceptedRange(initialAcceptedStrain, finalAcceptedStrain),
            rampTimeConsideration,
            rSquared,
            totalRss,
            totalIterations,
            combinedConfidenceIntervals);
    }

    private readonly record struct PreparedCycle(
        CurveSegment[] OriginalCycle,
        CurveSegment EvaluationSegment,
        RampTimeConsideration Consideration,
        double? RampTime,
        double RepresentativeStrain);
}
