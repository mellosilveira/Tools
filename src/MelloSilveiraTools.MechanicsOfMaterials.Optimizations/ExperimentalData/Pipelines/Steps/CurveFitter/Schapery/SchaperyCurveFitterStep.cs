using MelloSilveiraTools.Mathematics.Factories.Functions;
using MelloSilveiraTools.Mathematics.Functions;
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
using System.Runtime.CompilerServices;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Schapery;

/// <summary>
/// Curve fitting pipeline step for the Schapery non-linear viscoelastic model.
/// Evaluates applicable <see cref="RampTimeConsideration"/> regimes and consolidates strain-dependent
/// Helmholtz functions <c>hₑ(ε)</c> and <c>h₂(ε)</c> across multiple strain cycles.
/// </summary>
/// <param name="logger">The logger instance.</param>
/// <param name="mechanicalModelCalculator">The calculator for Schapery viscoelastic constitutive equations.</param>
/// <param name="curveFitter">The optimization engine for non-linear regression.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="functionFactory">Factory constructing mathematical functions.</param>
/// <param name="functionCurveFitterFactory">Factory resolving <see cref="IFunctionCurveFitter"/> instances by <see cref="MelloSilveiraTools.Mathematics.Models.FunctionType"/>.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
/// <param name="coarseTimeStepScales">Optional coarse-to-fine time-step scale multipliers. When <see langword="null"/>, defaults to the step base values.</param>
public sealed class SchaperyCurveFitterStep(
    ILogger<SchaperyCurveFitterStep> logger,
    ISchaperyModelCalculator mechanicalModelCalculator,
    ICurveFitter curveFitter,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    FunctionFactory functionFactory,
    FunctionCurveFitterFactory functionCurveFitterFactory,
    double targetRSquared,
    double confidenceLevel = 0.95,
    IReadOnlyList<double>? coarseTimeStepScales = null)
    : StrainDependentCurveFitterStepBase(logger, goodnessOfFitCalculator, functionFactory, functionCurveFitterFactory, targetRSquared, confidenceLevel, coarseTimeStepScales)
{
    private static readonly double[] LinearLowerBounds = [1e-6, 1e-6, 1e-4];
    private static readonly double[] LinearUpperBounds = [1e5, 1e3, 0.95];
    private static readonly double[] HelmholtzInitialParameters = [1.0, 1.0];
    private static readonly double[] HelmholtzLowerBounds = [1e-6, 1e-6];
    private static readonly double[] HelmholtzUpperBounds = [1e3, 1e3];
    private static readonly double[] LinearEndpointInitialParameters = [1.0, 1.0, 1.0];
    private static readonly double[] LinearEndpointLowerBounds = [1e-6, 1e-6, 1e-6];
    private static readonly double[] LinearEndpointUpperBounds = [1e3, 1e3, 1e3];
    private static readonly double[] DualLinearLowerBounds = [1e-6, 1e-6, 1e-6, 1e-6];
    private static readonly double[] DualLinearUpperBounds = [1e3, 1e3, 1e3, 1e3];
    private static readonly double[][] ScalarHelmholtzAltStarts =
    [
        [0.5, 0.5],
        [2.0, 0.2],
        [0.2, 2.0],
        [3.0, 3.0]
    ];
    private static readonly double[][] LinearEndpointHelmholtzAltStarts =
    [
        [0.5, 1.5, 1.0],
        [1.5, 0.5, 1.0],
        [0.8, 2.5, 0.8],
        [2.0, 4.0, 1.2]
    ];
    private static readonly ConstantFunction AnchorHelmholtzFunction = new(1.0);

    /// <inheritdoc />
    protected override string MechanicalModelName => nameof(MechanicalModel.Schapery);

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

        (CurveCycle[] orderedCycles, double[] peakStrains, _, _, CurveSegment[] allOriginalSegments) = PrepareOrderedCycles(cycles);
        RampTimeConsideration rampTimeConsideration = RampTimeConsideration.ConsiderWithViscoelasticEffect;

        if (orderedCycles.Length == 1)
        {
            (MechanicalModelCurveFitOutput anchorOutput, _) = FitAnchorLinear(orderedCycles[0], rampTimeConsideration);
            yield return anchorOutput;
        }
        else
        {
            for (int i = 0; i < orderedCycles.Length; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                (MechanicalModelCurveFitOutput anchorOutput, IReadOnlyList<MechanicalModelParameterConfidenceInterval> linearConfidenceIntervals) = FitAnchorLinear(orderedCycles[i], rampTimeConsideration);
                yield return anchorOutput;

                (double Strain, double He, double H2)[] helmholtzValues = new (double Strain, double He, double H2)[orderedCycles.Length];
                int totalIterations = anchorOutput.Iterations;

                for (int j = 0; j < orderedCycles.Length; j++)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (j == i)
                    {
                        helmholtzValues[j] = (peakStrains[j], 1.0, 1.0);
                        continue;
                    }

                    (MechanicalModelCurveFitOutput remainingOutput, double he, double h2) = FitRemainingHelmholtz(orderedCycles[j], rampTimeConsideration, linearConfidenceIntervals);
                    yield return remainingOutput;

                    helmholtzValues[j] = (peakStrains[j], he, h2);
                    totalIterations += remainingOutput.Iterations;
                }

                yield return BuildConsolidatedOutput(
                    orderedCycles,
                    allOriginalSegments,
                    rampTimeConsideration,
                    linearConfidenceIntervals,
                    helmholtzValues,
                    totalIterations);
            }
        }

        await Task.CompletedTask;
    }

    private (MechanicalModelCurveFitOutput Output, IReadOnlyList<MechanicalModelParameterConfidenceInterval> LinearParameters) FitAnchorLinear(CurveCycle cycle, RampTimeConsideration consideration)
    {
        CurveSegment combinedCycle = cycle.Combined;
        double rampTime = cycle.RampTime;

        double initialStrain = cycle.MinStrain;
        double finalStrain = cycle.PeakStrain;

        double rawInitialGe = Math.Abs(finalStrain) > DegenerateStrainSpanTolerance
            ? combinedCycle.ExperimentalStress.Span[^1] / finalStrain
            : 1.0;
        double initialGe = double.IsFinite(rawInitialGe)
            ? Math.Clamp(rawInitialGe, LinearLowerBounds[0], LinearUpperBounds[0])
            : 1.0;
        MechanicalModelInput<SchaperyConstitutiveParameters> baseInput = CreateModelInput<SchaperyConstitutiveParameters>(combinedCycle, consideration, rampTime);

        CurveFitInput anchorInput = new()
        {
            IndependentVariables = [combinedCycle.TimePoints],
            DependentVariable = combinedCycle.ExperimentalStress,
            Calculate = CreateModelEvaluator(
                baseInput,
                static parameters => new SchaperyConstitutiveParameters
                {
                    Ge = parameters[0],
                    TransientRelaxationFunction = new PowerLaw([parameters[1], parameters[2]]),
                    He = AnchorHelmholtzFunction,
                    H1 = AnchorHelmholtzFunction,
                    H2 = AnchorHelmholtzFunction
                },
                mechanicalModelCalculator.CalculateStress),
            InitialParameters = [initialGe, 0.1, 0.05],
            LowerBounds = LinearLowerBounds,
            UpperBounds = LinearUpperBounds,
            Profile = CurveFitProfile.Automatic,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        CurveFitOutput anchorOutput = curveFitter.Fit(anchorInput);
        if (anchorOutput.GoodnessOfFit.RSquared < TargetRSquared)
            anchorOutput = AlternativeFit(combinedCycle, initialGe, anchorInput, anchorOutput);

        List<MechanicalModelParameterConfidenceInterval> linearConfidenceIntervals =
        [
            new(nameof(SchaperyConstitutiveParameters.Ge), anchorOutput.ConfidenceIntervals[0]),
            new($"{nameof(SchaperyConstitutiveParameters.TransientRelaxationFunction)}_C", anchorOutput.ConfidenceIntervals[1]),
            new($"{nameof(SchaperyConstitutiveParameters.TransientRelaxationFunction)}_n", anchorOutput.ConfidenceIntervals[2])
        ];

        ConstantFunction unitHelmholtz = new(1.0, initialStrain, finalStrain);
        SchaperyConstitutiveParameters anchorParameters = CreateSchaperyParameters(
            anchorOutput.ConfidenceIntervals[0].Value,
            anchorOutput.ConfidenceIntervals[1].Value,
            anchorOutput.ConfidenceIntervals[2].Value,
            unitHelmholtz,
            unitHelmholtz,
            initialStrain,
            finalStrain);

        MechanicalModelCurveFitOutput output = CreateCurveFitOutput(
            cycle.Segments,
            linearConfidenceIntervals,
            anchorParameters,
            new AcceptedRange(initialStrain, finalStrain),
            consideration,
            anchorOutput.GoodnessOfFit.ResidualSumOfSquares,
            anchorOutput.GoodnessOfFit.TotalSumOfSquares,
            anchorOutput.Iterations);

        return (output, linearConfidenceIntervals);
    }

    private CurveFitOutput AlternativeFit(CurveSegment combinedCycle, double initialGe, CurveFitInput anchorInput, CurveFitOutput anchorOutput)
    {
        double rawPreStrainGe = Math.Abs(combinedCycle.ExperimentalStrain.Span[0]) > DegenerateStrainSpanTolerance
            ? combinedCycle.ExperimentalStress.Span[0] / combinedCycle.ExperimentalStrain.Span[0]
            : initialGe;
        double preStrainInitialGe = double.IsFinite(rawPreStrainGe) ? rawPreStrainGe : initialGe;
        double[][] altStarts =
        [
            [preStrainInitialGe, 2.0, 0.05],
            [preStrainInitialGe * 0.7, 3.0, 0.08],
            [initialGe * 0.5, 1.0, 0.03]
        ];

        return FitWithAlternativeStarts(curveFitter, anchorInput, anchorOutput, altStarts, "Alternative Schapery anchor initial start failed; retaining best fit so far.");
    }

    private (MechanicalModelCurveFitOutput Output, double He, double H2) FitRemainingHelmholtz(CurveCycle cycle, RampTimeConsideration consideration, IReadOnlyList<MechanicalModelParameterConfidenceInterval> linearConfidenceIntervals)
    {
        CurveSegment combinedCycle = cycle.Combined;
        double rampTime = cycle.RampTime;
        double ge = linearConfidenceIntervals[0].Value;
        double c = linearConfidenceIntervals[1].Value;
        double n = linearConfidenceIntervals[2].Value;
        PowerLaw transientRelaxationFunction = new([c, n]);

        double minStrain = cycle.MinStrain;
        double maxStrain = cycle.PeakStrain;
        double strainSpan = maxStrain - minStrain;

        MechanicalModelInput<SchaperyConstitutiveParameters> baseInput = CreateModelInput<SchaperyConstitutiveParameters>(combinedCycle, consideration, rampTime);

        if (strainSpan <= DegenerateStrainSpanTolerance)
            return FitScalarHelmholtz(cycle.Segments, combinedCycle, consideration, baseInput, ge, c, n, transientRelaxationFunction, minStrain, maxStrain);

        return FitLinearEndpointHelmholtz(cycle.Segments, combinedCycle, consideration, baseInput, ge, c, n, transientRelaxationFunction, minStrain, maxStrain);
    }

    private (MechanicalModelCurveFitOutput Output, double He, double H2) FitScalarHelmholtz(
        CurveSegment[] cycle,
        CurveSegment combinedCycle,
        RampTimeConsideration consideration,
        MechanicalModelInput<SchaperyConstitutiveParameters> baseInput,
        double ge,
        double c,
        double n,
        PowerLaw transientRelaxationFunction,
        double minStrain,
        double maxStrain)
    {
        CurveFitInput segmentInput = new()
        {
            IndependentVariables = [combinedCycle.TimePoints],
            DependentVariable = combinedCycle.ExperimentalStress,
            Calculate = CreateModelEvaluator(
                baseInput,
                parameters => new SchaperyConstitutiveParameters
                {
                    Ge = ge,
                    TransientRelaxationFunction = transientRelaxationFunction,
                    He = new ConstantFunction(parameters[0]),
                    H1 = AnchorHelmholtzFunction,
                    H2 = new ConstantFunction(parameters[1])
                },
                mechanicalModelCalculator.CalculateStress),
            InitialParameters = HelmholtzInitialParameters,
            LowerBounds = HelmholtzLowerBounds,
            UpperBounds = HelmholtzUpperBounds,
            Profile = CurveFitProfile.Automatic,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        CurveFitOutput segmentOutput = FitWithAlternativeStarts(
            curveFitter,
            segmentInput,
            curveFitter.Fit(segmentInput),
            ScalarHelmholtzAltStarts,
            "Alternative Schapery scalar Helmholtz initial start failed; retaining best fit so far.");

        double he = segmentOutput.ConfidenceIntervals[0].Value;
        double h2 = segmentOutput.ConfidenceIntervals[1].Value;
        SchaperyConstitutiveParameters constitutiveParameters = CreateSchaperyParameters(
            ge,
            c,
            n,
            new ConstantFunction(he, minStrain, maxStrain),
            new ConstantFunction(h2, minStrain, maxStrain),
            minStrain,
            maxStrain);

        List<MechanicalModelParameterConfidenceInterval> labeledConfidenceIntervals =
        [
            new(nameof(SchaperyConstitutiveParameters.He), segmentOutput.ConfidenceIntervals[0]),
            new(nameof(SchaperyConstitutiveParameters.H2), segmentOutput.ConfidenceIntervals[1])
        ];

        MechanicalModelCurveFitOutput output = CreateCurveFitOutput(
            cycle,
            labeledConfidenceIntervals,
            constitutiveParameters,
            new AcceptedRange(minStrain, maxStrain),
            consideration,
            segmentOutput.GoodnessOfFit.ResidualSumOfSquares,
            segmentOutput.GoodnessOfFit.TotalSumOfSquares,
            segmentOutput.Iterations);

        return (output, he, h2);
    }

    private (MechanicalModelCurveFitOutput Output, double He, double H2) FitLinearEndpointHelmholtz(
        CurveSegment[] cycle,
        CurveSegment combinedCycle,
        RampTimeConsideration consideration,
        MechanicalModelInput<SchaperyConstitutiveParameters> baseInput,
        double ge,
        double c,
        double n,
        PowerLaw transientRelaxationFunction,
        double minStrain,
        double maxStrain)
    {
        CurveFitInput linearHeInput = new()
        {
            IndependentVariables = [combinedCycle.TimePoints],
            DependentVariable = combinedCycle.ExperimentalStress,
            Calculate = CreateModelEvaluator(
                baseInput,
                parameters => new SchaperyConstitutiveParameters
                {
                    Ge = ge,
                    TransientRelaxationFunction = transientRelaxationFunction,
                    He = BuildEndpointLinearFunction(parameters[0], parameters[1], minStrain, maxStrain),
                    H1 = AnchorHelmholtzFunction,
                    H2 = new ConstantFunction(parameters[2])
                },
                mechanicalModelCalculator.CalculateStress),
            InitialParameters = LinearEndpointInitialParameters,
            LowerBounds = LinearEndpointLowerBounds,
            UpperBounds = LinearEndpointUpperBounds,
            Profile = CurveFitProfile.Automatic,
            TargetRSquared = TargetRSquared,
            ConfidenceLevel = ConfidenceLevel
        };

        CurveFitOutput stageAOutput = FitWithAlternativeStarts(
            curveFitter,
            linearHeInput,
            curveFitter.Fit(linearHeInput),
            LinearEndpointHelmholtzAltStarts,
            "Alternative Schapery endpoint-linear He initial start failed; retaining best fit so far.");

        double heMin = stageAOutput.ConfidenceIntervals[0].Value;
        double heMax = stageAOutput.ConfidenceIntervals[1].Value;
        double h2Scalar = stageAOutput.ConfidenceIntervals[2].Value;
        int totalIterations = stageAOutput.Iterations;

        if (stageAOutput.GoodnessOfFit.RSquared < TargetRSquared)
        {
            CurveFitInput dualLinearInput = linearHeInput with
            {
                Calculate = CreateModelEvaluator(
                    baseInput,
                    parameters => new SchaperyConstitutiveParameters
                    {
                        Ge = ge,
                        TransientRelaxationFunction = transientRelaxationFunction,
                        He = BuildEndpointLinearFunction(parameters[0], parameters[1], minStrain, maxStrain),
                        H1 = AnchorHelmholtzFunction,
                        H2 = BuildEndpointLinearFunction(parameters[2], parameters[3], minStrain, maxStrain)
                    },
                    mechanicalModelCalculator.CalculateStress),
                InitialParameters = [heMin, heMax, h2Scalar, h2Scalar],
                LowerBounds = DualLinearLowerBounds,
                UpperBounds = DualLinearUpperBounds
            };

            try
            {
                CurveFitOutput stageBOutput = curveFitter.Fit(dualLinearInput);
                totalIterations += stageBOutput.Iterations;
                if (IsBetterRSquared(stageBOutput.GoodnessOfFit.RSquared, stageAOutput.GoodnessOfFit.RSquared))
                {
                    double stageBHeMin = stageBOutput.ConfidenceIntervals[0].Value;
                    double stageBHeMax = stageBOutput.ConfidenceIntervals[1].Value;
                    double stageBH2Min = stageBOutput.ConfidenceIntervals[2].Value;
                    double stageBH2Max = stageBOutput.ConfidenceIntervals[3].Value;

                    double stageBTCrit = ResolveStudentTCriticalValue(stageBOutput.ConfidenceIntervals);
                    IReadOnlyList<ParameterConfidenceInterval> heLinearCis = PropagateEndpointLinearConfidenceIntervals(
                        stageBOutput.ConfidenceIntervals[0],
                        stageBOutput.ConfidenceIntervals[1],
                        minStrain,
                        maxStrain,
                        stageBTCrit,
                        ConfidenceLevel);
                    IReadOnlyList<ParameterConfidenceInterval> h2LinearCis = PropagateEndpointLinearConfidenceIntervals(
                        stageBOutput.ConfidenceIntervals[2],
                        stageBOutput.ConfidenceIntervals[3],
                        minStrain,
                        maxStrain,
                        stageBTCrit,
                        ConfidenceLevel);

                    List<MechanicalModelParameterConfidenceInterval> dualCis =
                    [
                        .. CreateIndexedConfidenceIntervals(heLinearCis, nameof(SchaperyConstitutiveParameters.He), 0),
                        .. CreateIndexedConfidenceIntervals(h2LinearCis, nameof(SchaperyConstitutiveParameters.H2), heLinearCis.Count)
                    ];

                    SchaperyConstitutiveParameters dualParameters = CreateSchaperyParameters(
                        ge,
                        c,
                        n,
                        BuildEndpointLinearFunction(stageBHeMin, stageBHeMax, minStrain, maxStrain),
                        BuildEndpointLinearFunction(stageBH2Min, stageBH2Max, minStrain, maxStrain),
                        minStrain,
                        maxStrain);

                    MechanicalModelCurveFitOutput dualOutput = CreateCurveFitOutput(
                        cycle,
                        dualCis,
                        dualParameters,
                        new AcceptedRange(minStrain, maxStrain),
                        consideration,
                        stageBOutput.GoodnessOfFit.ResidualSumOfSquares,
                        stageBOutput.GoodnessOfFit.TotalSumOfSquares,
                        totalIterations);

                    return (dualOutput, stageBHeMax, stageBH2Max);
                }
            }
            catch (Exception ex)
            {
                Logger.LogDebug(ex, "Schapery dual endpoint-linear Helmholtz escalation failed; retaining linear He + scalar H2 fit.");
            }
        }

        double tCrit = ResolveStudentTCriticalValue(stageAOutput.ConfidenceIntervals);
        IReadOnlyList<ParameterConfidenceInterval> heCis = PropagateEndpointLinearConfidenceIntervals(
            stageAOutput.ConfidenceIntervals[0],
            stageAOutput.ConfidenceIntervals[1],
            minStrain,
            maxStrain,
            tCrit,
            ConfidenceLevel);

        List<MechanicalModelParameterConfidenceInterval> labeledCis =
        [
            .. CreateIndexedConfidenceIntervals(heCis, nameof(SchaperyConstitutiveParameters.He), 0),
            new(nameof(SchaperyConstitutiveParameters.H2), stageAOutput.ConfidenceIntervals[2] with { Index = heCis.Count })
        ];

        SchaperyConstitutiveParameters constitutiveParameters = CreateSchaperyParameters(
            ge,
            c,
            n,
            BuildEndpointLinearFunction(heMin, heMax, minStrain, maxStrain),
            new ConstantFunction(h2Scalar, minStrain, maxStrain),
            minStrain,
            maxStrain);

        MechanicalModelCurveFitOutput output = CreateCurveFitOutput(
            cycle,
            labeledCis,
            constitutiveParameters,
            new AcceptedRange(minStrain, maxStrain),
            consideration,
            stageAOutput.GoodnessOfFit.ResidualSumOfSquares,
            stageAOutput.GoodnessOfFit.TotalSumOfSquares,
            totalIterations);

        return (output, heMax, h2Scalar);
    }

    private MechanicalModelCurveFitOutput BuildConsolidatedOutput(
        IReadOnlyList<CurveCycle> cycles,
        IReadOnlyList<CurveSegment> allSegments,
        RampTimeConsideration consideration,
        IReadOnlyList<MechanicalModelParameterConfidenceInterval> linearConfidenceIntervals,
        (double Strain, double He, double H2)[] helmholtzValues,
        int totalIterations)
    {
        double[] strains = new double[helmholtzValues.Length];
        double[] hePoints = new double[helmholtzValues.Length];
        double[] h2Points = new double[helmholtzValues.Length];
        for (int i = 0; i < helmholtzValues.Length; i++)
        {
            strains[i] = helmholtzValues[i].Strain;
            hePoints[i] = helmholtzValues[i].He;
            h2Points[i] = helmholtzValues[i].H2;
        }

        double minStrain = cycles[0].MinStrain;
        double maxStrain = cycles[0].PeakStrain;
        for (int i = 1; i < cycles.Count; i++)
        {
            if (cycles[i].MinStrain < minStrain)
                minStrain = cycles[i].MinStrain;

            if (cycles[i].PeakStrain > maxStrain)
                maxStrain = cycles[i].PeakStrain;
        }

        (Function heFn, _, _, int heIterations, IReadOnlyList<ParameterConfidenceInterval> heCis) =
            FitStrainDependentFunction(strains, hePoints, minStrain, maxStrain);
        (Function h2Fn, _, _, int h2Iterations, IReadOnlyList<ParameterConfidenceInterval> h2Cis) =
            FitStrainDependentFunction(strains, h2Points, minStrain, maxStrain);

        SchaperyConstitutiveParameters constitutiveParameters = CreateSchaperyParameters(
            linearConfidenceIntervals[0].Value,
            linearConfidenceIntervals[1].Value,
            linearConfidenceIntervals[2].Value,
            heFn,
            h2Fn,
            minStrain,
            maxStrain);

        List<MechanicalModelParameterConfidenceInterval> combinedConfidenceIntervals =
        [
            .. linearConfidenceIntervals,
            .. CreateIndexedConfidenceIntervals(heCis, nameof(SchaperyConstitutiveParameters.He), linearConfidenceIntervals.Count),
            .. CreateIndexedConfidenceIntervals(h2Cis, nameof(SchaperyConstitutiveParameters.H2), linearConfidenceIntervals.Count + heCis.Count)
        ];

        GoodnessOfFitMetrics metrics = EvaluateConsolidatedFit(
            mechanicalModelCalculator,
            cycles,
            constitutiveParameters,
            consideration,
            combinedConfidenceIntervals.Count);
        double rSquared = metrics.RSquared;

        int cumulativeIterations = totalIterations + heIterations + h2Iterations;

        if (rSquared < TargetRSquared)
        {
            (SchaperyConstitutiveParameters? polishedParams,
             List<MechanicalModelParameterConfidenceInterval>? polishedCis,
             GoodnessOfFitMetrics polishedMetrics,
             double polishedRSquared,
             int polishIterations) = TryPolishConsolidatedFit(
                cycles,
                consideration,
                constitutiveParameters,
                strains,
                minStrain,
                maxStrain,
                rSquared);

            cumulativeIterations += polishIterations;
            if (polishedParams is not null && polishedCis is not null && IsBetterRSquared(polishedRSquared, rSquared))
            {
                constitutiveParameters = polishedParams;
                combinedConfidenceIntervals = polishedCis;
                metrics = polishedMetrics;
            }
        }

        return CreateCurveFitOutput(
            allSegments,
            combinedConfidenceIntervals,
            constitutiveParameters,
            new AcceptedRange(minStrain, maxStrain),
            consideration,
            metrics.ResidualSumOfSquares,
            metrics.TotalSumOfSquares,
            cumulativeIterations);
    }

    private (SchaperyConstitutiveParameters? Parameters,
             List<MechanicalModelParameterConfidenceInterval>? ConfidenceIntervals,
             GoodnessOfFitMetrics Metrics,
             double RSquared,
             int Iterations) TryPolishConsolidatedFit(
        IReadOnlyList<CurveCycle> cycles,
        RampTimeConsideration consideration,
        SchaperyConstitutiveParameters initialParameters,
        double[] peakStrains,
        double minStrain,
        double maxStrain,
        double baselineRSquared)
    {
        try
        {
            HelmholtzParameterization heSpec = BuildHelmholtzParameterization(initialParameters.He, minStrain, maxStrain);
            HelmholtzParameterization h2Spec = BuildHelmholtzParameterization(initialParameters.H2, minStrain, maxStrain);

            double[] initialVector =
            [
                initialParameters.Ge,
                initialParameters.TransientRelaxationFunction.Coefficients[0],
                initialParameters.TransientRelaxationFunction.Coefficients[1],
                .. heSpec.InitialValues,
                .. h2Spec.InitialValues
            ];
            double[] lowerBounds = [.. LinearLowerBounds, .. heSpec.LowerBounds, .. h2Spec.LowerBounds];
            double[] upperBounds = [.. LinearUpperBounds, .. heSpec.UpperBounds, .. h2Spec.UpperBounds];
            for (int k = 0; k < initialVector.Length; k++)
                initialVector[k] = Math.Clamp(initialVector[k], lowerBounds[k], upperBounds[k]);

            int heOffset = 3;
            int h2Offset = 3 + heSpec.ParameterCount;

            (double[] cycleIndices, double[] timePoints, double[] observedStresses, MechanicalModelInput<SchaperyConstitutiveParameters>[] baseInputs) =
                BuildMultiCycleOptimizationData<SchaperyConstitutiveParameters>(cycles, consideration, maxPointsPerCycle: 50);

            CurveFitInput polishInput = new()
            {
                IndependentVariables = [cycleIndices, timePoints],
                DependentVariable = observedStresses,
                Calculate = CreateMultiCycleModelEvaluator(
                    baseInputs,
                    parameters => CreateSchaperyParameters(
                        parameters[0],
                        parameters[1],
                        parameters[2],
                        heSpec.BuildFunction(parameters.AsSpan(heOffset, heSpec.ParameterCount)),
                        h2Spec.BuildFunction(parameters.AsSpan(h2Offset, h2Spec.ParameterCount)),
                        minStrain,
                        maxStrain),
                    mechanicalModelCalculator.CalculateStress),
                InitialParameters = initialVector,
                LowerBounds = lowerBounds,
                UpperBounds = upperBounds,
                MaxIterations = 50,
                Tolerance = 1e-4,
                Profile = CurveFitProfile.Standard,
                TargetRSquared = TargetRSquared,
                ConfidenceLevel = ConfidenceLevel
            };

            CurveFitOutput polishOutput = curveFitter.Fit(polishInput);
            double[] opt = polishOutput.OptimizedParameters;
            Function polishedHe = heSpec.BuildFunction(opt.AsSpan(heOffset, heSpec.ParameterCount));
            Function polishedH2 = h2Spec.BuildFunction(opt.AsSpan(h2Offset, h2Spec.ParameterCount));

            bool hePositive = IsPositiveAcrossDomain(polishedHe, minStrain, maxStrain, peakStrains);
            bool h2Positive = IsPositiveAcrossDomain(polishedH2, minStrain, maxStrain, peakStrains);
            if (!hePositive || !h2Positive)
                return (null, null, default!, baselineRSquared, polishOutput.Iterations);

            SchaperyConstitutiveParameters polishedParams = CreateSchaperyParameters(
                opt[0],
                opt[1],
                opt[2],
                polishedHe,
                polishedH2,
                minStrain,
                maxStrain);

            double tCrit = ResolveStudentTCriticalValue(polishOutput.ConfidenceIntervals);
            IReadOnlyList<ParameterConfidenceInterval> heCis = heSpec.MapConfidenceIntervals(polishOutput.ConfidenceIntervals, heOffset, tCrit, ConfidenceLevel);
            IReadOnlyList<ParameterConfidenceInterval> h2Cis = h2Spec.MapConfidenceIntervals(polishOutput.ConfidenceIntervals, h2Offset, tCrit, ConfidenceLevel);

            List<MechanicalModelParameterConfidenceInterval> labeledCis =
            [
                new(nameof(SchaperyConstitutiveParameters.Ge), polishOutput.ConfidenceIntervals[0] with { Index = 0 }),
                new($"{nameof(SchaperyConstitutiveParameters.TransientRelaxationFunction)}_C", polishOutput.ConfidenceIntervals[1] with { Index = 1 }),
                new($"{nameof(SchaperyConstitutiveParameters.TransientRelaxationFunction)}_n", polishOutput.ConfidenceIntervals[2] with { Index = 2 }),
                .. CreateIndexedConfidenceIntervals(heCis, nameof(SchaperyConstitutiveParameters.He), 3),
                .. CreateIndexedConfidenceIntervals(h2Cis, nameof(SchaperyConstitutiveParameters.H2), 3 + heCis.Count)
            ];

            GoodnessOfFitMetrics metrics = EvaluateConsolidatedFit(
                mechanicalModelCalculator,
                cycles,
                polishedParams,
                consideration,
                3 + heSpec.ParameterCount + h2Spec.ParameterCount);
            double rSquared = metrics.RSquared;

            if (!IsBetterRSquared(rSquared, baselineRSquared))
                return (null, null, default!, baselineRSquared, polishOutput.Iterations);

            return (polishedParams, labeledCis, metrics, rSquared, polishOutput.Iterations);
        }
        catch (Exception ex)
        {
            Logger.LogDebug(ex, "Consolidated joint polish did not improve Schapery multi-cycle fit; retaining initial consolidated parameters.");
            return (null, null, default!, baselineRSquared, 0);
        }
    }

    private static HelmholtzParameterization BuildHelmholtzParameterization(Function function, double minStrain, double maxStrain)
    {
        double strainSpan = maxStrain - minStrain;
        if (function is ConstantFunction or PolynomialFunction && strainSpan > DegenerateStrainSpanTolerance)
        {
            double vMin = Math.Clamp(function.Calculate(minStrain), 1e-3, 1e3);
            double vMax = Math.Clamp(function.Calculate(maxStrain), 1e-3, 1e3);
            return new HelmholtzParameterization(
                [vMin, vMax],
                [1e-6, 1e-6],
                [1e3, 1e3],
                span => BuildEndpointLinearFunction(span[0], span[1], minStrain, maxStrain),
                (rawCis, offset, tCrit, confidenceLevel) => PropagateEndpointLinearConfidenceIntervals(
                    rawCis[offset],
                    rawCis[offset + 1],
                    minStrain,
                    maxStrain,
                    tCrit,
                    confidenceLevel));
        }

        if (function is ExponentialFunction)
        {
            return new HelmholtzParameterization(
                [function.Coefficients[0], function.Coefficients[1]],
                [1e-6, -50.0],
                [1e3, 50.0],
                span => new ExponentialFunction([span[0], span[1]], minStrain, maxStrain),
                static (rawCis, offset, _, _) => [rawCis[offset], rawCis[offset + 1]]);
        }

        if (function is LogarithmicFunction)
        {
            return new HelmholtzParameterization(
                [function.Coefficients[1], function.Coefficients[2]],
                [-1e3, 1e-6],
                [1e3, 1e6],
                span => new LogarithmicFunction([0.0, span[0], span[1]], minStrain, maxStrain),
                static (rawCis, offset, _, confidenceLevel) =>
                [
                    new ParameterConfidenceInterval(0, 0.0, 0.0, 0.0, 0.0, confidenceLevel),
                    rawCis[offset] with { Index = 1 },
                    rawCis[offset + 1] with { Index = 2 }
                ]);
        }

        double constantInit = Math.Clamp(function.Calculate(minStrain), 1e-3, 1e3);
        return new HelmholtzParameterization(
            [constantInit],
            [1e-6],
            [1e3],
            span => new ConstantFunction(span[0], minStrain, maxStrain),
            static (rawCis, offset, _, _) => [rawCis[offset]]);
    }

    private sealed record HelmholtzParameterization(
        double[] InitialValues,
        double[] LowerBounds,
        double[] UpperBounds,
        Func<ReadOnlySpan<double>, Function> BuildFunction,
        Func<IReadOnlyList<ParameterConfidenceInterval>, int, double, double, IReadOnlyList<ParameterConfidenceInterval>> MapConfidenceIntervals)
    {
        public int ParameterCount => InitialValues.Length;
    }

    private static SchaperyConstitutiveParameters CreateSchaperyParameters(double ge, double c, double n, Function he, Function h2, double minStrain, double maxStrain) => new()
    {
        Ge = ge,
        TransientRelaxationFunction = new PowerLaw([c, n], minStrain, maxStrain),
        He = he,
        H1 = new ConstantFunction(1.0, minStrain, maxStrain),
        H2 = h2
    };
}
