using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExtensionMethods;
using System.Runtime.CompilerServices;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;

/// <summary>
/// Shared base step for quasi-linear viscoelastic (QLV) models (<c>Fung</c> and <c>SimplifiedFung</c>).
/// Executes two calibrations per validated cycle (<c>[Ramp, Relaxation]</c>, <c>[Ramp, Relaxation, Descent]</c>, or <c>[Ramp, Relaxation, Descent, Recovery]</c>):
/// sequential ramp/relaxation identification followed by full-cycle extrapolation (<see cref="RampTimeConsideration.ConsiderWithoutViscoelasticEffect"/>),
/// and coarse-to-fine (<c>1000× → 100× → 10× → 1×</c>) global hereditary regression (<see cref="RampTimeConsideration.ConsiderWithViscoelasticEffect"/>).
/// </summary>
/// <typeparam name="TConstitutiveParameters">Concrete QLV constitutive parameters type.</typeparam>
/// <typeparam name="TReducedRelaxationFunction">Concrete reduced relaxation function representation.</typeparam>
/// <param name="mechanicalModelCalculator">The QLV model calculator.</param>
/// <param name="curveFitter">Optimization engine for non-linear regression.</param>
/// <param name="goodnessOfFitCalculator">Calculator computing Adjusted R², RMSE, AIC, and BIC goodness-of-fit metrics.</param>
/// <param name="targetRSquared">Mandatory target R² determination coefficient for early-exit and precision monitoring.</param>
/// <param name="confidenceLevel">Desired confidence level for parameter interval estimation (e.g. 0.95 for 95%). Defaults to 0.95.</param>
public abstract class QuasiLinearCurveFitterStepBase<TConstitutiveParameters, TReducedRelaxationFunction>(
    IQuasiLinearModelCalculator<TConstitutiveParameters, TReducedRelaxationFunction> mechanicalModelCalculator,
    ICurveFitter curveFitter,
    IGoodnessOfFitCalculator goodnessOfFitCalculator,
    double targetRSquared,
    double confidenceLevel = 0.95)
    : MechanicalModelCurveFitterStepBase(goodnessOfFitCalculator, targetRSquared, confidenceLevel)
    where TConstitutiveParameters : QuasiLinearConstitutiveParameters<TReducedRelaxationFunction>, new()
    where TReducedRelaxationFunction : class
{
    private const int MinPointsPerStageSegment = 5;
    private static readonly double[] CoarseTimeStepScales = [1000.0, 100.0, 10.0];
    private static readonly double[] RampLowerBounds = [1e-6, 0.0];
    private static readonly double[] RampUpperBounds = [1e6, 100.0];

    /// <inheritdoc />
    protected override LoadResponseRelationship LoadResponseRelationship => LoadResponseRelationship.StressStrain;

    /// <inheritdoc />
    protected override ViscoelasticEffect ViscoelasticEffect => ViscoelasticEffect.Relaxation;

    /// <inheritdoc />
    public override async IAsyncEnumerable<MechanicalModelCurveFitOutput> ExecuteAsync(CurveSegment[] segments, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        yield return FitSequentialWithoutViscoelasticEffect(segments, cancellationToken);
        yield return FitGlobalWithViscoelasticEffect(segments, cancellationToken);

        await Task.CompletedTask;
    }

    /// <summary>
    /// Executes the sequential QLV calibration: (a) elastic constants on <c>Ramp</c>,
    /// (b) reduced relaxation parameters on <c>Relaxation</c> with <see cref="RampTimeConsideration.ConsiderWithoutViscoelasticEffect"/>,
    /// and (c) extrapolation of the fitted model across all segments of the cycle.
    /// </summary>
    /// <param name="cycle">The chronologically ordered segments in the cycle.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The full-cycle extrapolated QLV fit output.</returns>
    protected MechanicalModelCurveFitOutput FitSequentialWithoutViscoelasticEffect(CurveSegment[] cycle, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        CurveSegment ramp = cycle[0];
        CurveSegment relaxation = cycle[1];
        double rampTime = ramp.TimePoints[^1] - ramp.TimePoints[0];

        // (a) Fit elastic constants (A, B) on the ramp trajectory via the calculator's elastic response equation.
        double[] rampInitial = EstimateRampInitialParameters(ramp);
        MechanicalModelInput<TConstitutiveParameters> rampBaseInput = CreateModelInput<TConstitutiveParameters>(ramp, RampTimeConsideration.ConsiderWithoutViscoelasticEffect, rampTime);
        CurveFitInput rampInput = CreateFitInput(
            ramp.TimePoints,
            ramp.ExperimentalStress,
            CreateModelEvaluator(rampBaseInput, CreateElasticOnlyParameters, mechanicalModelCalculator.CalculateElasticResponse),
            RampLowerBounds,
            RampUpperBounds,
            rampInitial);

        CurveFitOutput rampOutput = curveFitter.Fit(rampInput);
        double fittedA = rampOutput.ConfidenceIntervals[0].Value;
        double fittedB = rampOutput.ConfidenceIntervals[1].Value;

        // (b) With (A, B) frozen from (a), fit reduced relaxation parameters strictly on the Relaxation segment.
        CurveSegment combinedSegment = cycle.Combine();
        MechanicalModelInput<TConstitutiveParameters> combinedBaseInput = CreateModelInput<TConstitutiveParameters>(combinedSegment, RampTimeConsideration.ConsiderWithoutViscoelasticEffect, rampTime);

        double[] relaxationLower = GetRelaxationLowerBounds();
        double[] relaxationUpper = GetRelaxationUpperBounds();
        int relaxationOffset = ramp.TimePoints.Length;
        int relaxationLength = relaxation.TimePoints.Length;
        double[] relaxationTimes = combinedSegment.TimePoints[relaxationOffset..(relaxationOffset + relaxationLength)];

        CurveFitInput relaxationInput = CreateFitInput(
            relaxationTimes,
            relaxation.ExperimentalStress,
            CreateModelEvaluator(
                combinedBaseInput,
                parameters => CreateConstitutiveParameters(fittedA, fittedB, CreateReducedRelaxationFunction(parameters)),
                mechanicalModelCalculator.CalculateStress),
            relaxationLower,
            relaxationUpper,
            EstimateInitialRelaxationParameters(relaxation));

        CurveFitOutput relaxationOutput = curveFitter.Fit(relaxationInput);
        double[] relaxationValues = relaxationOutput.OptimizedParameters;

        // (c) Extrapolate (A, B, G) across every segment in the cycle; if full-cycle R² < TargetRSquared,
        // apply Coordinated Cascade refinement under ConsiderWithoutViscoelasticEffect (keep-best R²).
        (double fullCycleRSquared, double fullCycleRss) = EvaluateFullCycleFit(combinedBaseInput, combinedSegment, fittedA, fittedB, relaxationValues);
        CycleFitResult baseline = new(
            rampOutput.ConfidenceIntervals[0],
            rampOutput.ConfidenceIntervals[1],
            relaxationValues,
            relaxationOutput.ConfidenceIntervals,
            0,
            fullCycleRSquared,
            fullCycleRss,
            rampOutput.Iterations + relaxationOutput.Iterations);

        CycleFitResult finalResult = RefineSequentialExtrapolationIfNeeded(cycle, combinedSegment, combinedBaseInput, relaxationLower, relaxationUpper, baseline, cancellationToken);
        return CreateQuasiLinearOutput(cycle, combinedSegment, RampTimeConsideration.ConsiderWithoutViscoelasticEffect, finalResult);
    }

    /// <summary>
    /// Fits the full combined cycle globally under <see cref="RampTimeConsideration.ConsiderWithViscoelasticEffect"/>
    /// using coarse-to-fine temporal refinement (<c>1000× → 100× → 10× → 1×</c>, preserving segment endpoints and at least 5 points per segment),
    /// returning only the final original-resolution output.
    /// </summary>
    /// <param name="cycle">The chronologically ordered segments in the cycle.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The final original-resolution globally fitted output.</returns>
    protected MechanicalModelCurveFitOutput FitGlobalWithViscoelasticEffect(CurveSegment[] cycle, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        double[] lowerBounds = [.. RampLowerBounds, .. GetRelaxationLowerBounds()];
        double[] upperBounds = [.. RampUpperBounds, .. GetRelaxationUpperBounds()];
        double[] initialParameters = Clamp([.. EstimateRampInitialParameters(cycle[0]), .. EstimateInitialRelaxationParameters(cycle[1])], lowerBounds, upperBounds);

        List<CurveSegment[]> stages = BuildCoarseToFineStages(cycle);
        CurveFitOutput? previousOutput = null;
        CurveSegment finalCombinedSegment = cycle.Combine();
        int totalIterations = 0;

        for (int stageIndex = 0; stageIndex < stages.Count; stageIndex++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            CurveSegment[] stageCycle = stages[stageIndex];
            CurveSegment stageCombined = stageIndex == stages.Count - 1 ? finalCombinedSegment : stageCycle.Combine();
            double stageRampTime = stageCycle[0].TimePoints[^1] - stageCycle[0].TimePoints[0];

            CurveFitInput stageInput = CreateFitInput(
                stageCombined.TimePoints,
                stageCombined.ExperimentalStress,
                CreateModelEvaluator(
                    CreateModelInput<TConstitutiveParameters>(stageCombined, RampTimeConsideration.ConsiderWithViscoelasticEffect, stageRampTime),
                    CreateFullConstitutiveParameters,
                    mechanicalModelCalculator.CalculateStress),
                lowerBounds,
                upperBounds,
                previousOutput is null ? initialParameters : Clamp(previousOutput.OptimizedParameters, lowerBounds, upperBounds));

            CurveFitOutput stageOutput = FitStage(stageInput, isWarmStarted: previousOutput is not null);
            totalIterations += stageOutput.Iterations;
            previousOutput = stageOutput;
        }

        CurveFitOutput finalOutput = previousOutput!;
        CycleFitResult result = new(
            finalOutput.ConfidenceIntervals[0],
            finalOutput.ConfidenceIntervals[1],
            [.. finalOutput.ConfidenceIntervals.Skip(2).Select(static ci => ci.Value)],
            finalOutput.ConfidenceIntervals,
            2,
            finalOutput.RSquared,
            finalOutput.ResidualSumOfSquares,
            totalIterations);

        return CreateQuasiLinearOutput(cycle, finalCombinedSegment, RampTimeConsideration.ConsiderWithViscoelasticEffect, result);
    }

    /// <summary>
    /// Returns lower bounds for the reduced relaxation optimization variables.
    /// </summary>
    /// <returns>Array of lower bounds matching the relaxation optimization vector.</returns>
    protected abstract double[] GetRelaxationLowerBounds();

    /// <summary>
    /// Returns upper bounds for the reduced relaxation optimization variables.
    /// </summary>
    /// <returns>Array of upper bounds matching the relaxation optimization vector.</returns>
    protected abstract double[] GetRelaxationUpperBounds();

    /// <summary>
    /// Estimates initial reduced relaxation optimization variables from the relaxation segment.
    /// </summary>
    /// <param name="relaxation">Experimental relaxation segment used for parameter initialization.</param>
    /// <returns>Initial relaxation parameter estimates.</returns>
    protected abstract double[] EstimateInitialRelaxationParameters(CurveSegment relaxation);

    /// <summary>
    /// Builds the concrete reduced relaxation function from optimized parameter values.
    /// </summary>
    /// <param name="relaxationValues">Optimized reduced relaxation variable values.</param>
    /// <returns>A concrete reduced relaxation representation.</returns>
    protected abstract TReducedRelaxationFunction CreateReducedRelaxationFunction(IReadOnlyList<double> relaxationValues);

    /// <summary>
    /// Creates concrete constitutive parameters from elastic ramp constants and a reduced relaxation function.
    /// </summary>
    /// <param name="elasticStressConstant">Fitted elastic stress multiplier <c>A</c>.</param>
    /// <param name="elasticPowerConstant">Fitted elastic exponent <c>B</c>.</param>
    /// <param name="reducedRelaxationFunction">Fitted reduced relaxation representation.</param>
    /// <returns>A populated constitutive parameter object.</returns>
    protected abstract TConstitutiveParameters CreateConstitutiveParameters(double elasticStressConstant, double elasticPowerConstant, TReducedRelaxationFunction reducedRelaxationFunction);

    /// <summary>
    /// Maps raw optimization confidence intervals starting at <paramref name="startIndex"/> into labeled model parameter intervals.
    /// </summary>
    /// <param name="rawConfidenceIntervals">Raw confidence intervals emitted by the optimizer.</param>
    /// <param name="startIndex">Zero-based index of the first relaxation parameter in <paramref name="rawConfidenceIntervals"/>.</param>
    /// <returns>Labeled confidence intervals for the reduced relaxation parameters.</returns>
    protected abstract IReadOnlyList<MechanicalModelParameterConfidenceInterval> BuildRelaxationConfidenceIntervals(IReadOnlyList<ParameterConfidenceInterval> rawConfidenceIntervals, int startIndex);

    private CurveFitInput CreateFitInput(double[] independentTimes, double[] dependentStress, Func<double[], double[], double> calculate, double[] lowerBounds, double[] upperBounds, double[] initialParameters) => new()
    {
        IndependentVariables = [independentTimes],
        DependentVariable = dependentStress,
        Calculate = calculate,
        LowerBounds = lowerBounds,
        UpperBounds = upperBounds,
        InitialParameters = initialParameters,
        Profile = CurveFitProfile.Automatic,
        TargetRSquared = TargetRSquared,
        ConfidenceLevel = ConfidenceLevel
    };

    private static TConstitutiveParameters CreateElasticOnlyParameters(double[] parameters) => new()
    {
        ElasticStressConstant = parameters[0],
        ElasticPowerConstant = parameters[1]
    };

    private TConstitutiveParameters CreateFullConstitutiveParameters(double[] parameters)
    {
        TReducedRelaxationFunction reducedFunction = CreateReducedRelaxationFunction(parameters[2..]);
        return CreateConstitutiveParameters(parameters[0], parameters[1], reducedFunction);
    }

    private (double RSquared, double ResidualSumOfSquares) EvaluateFullCycleFit(MechanicalModelInput<TConstitutiveParameters> combinedBaseInput, CurveSegment combinedSegment, double elasticStressConstant, double elasticPowerConstant, IReadOnlyList<double> relaxationValues)
    {
        TReducedRelaxationFunction fittedRelaxation = CreateReducedRelaxationFunction(relaxationValues);
        TConstitutiveParameters fullParameters = CreateConstitutiveParameters(elasticStressConstant, elasticPowerConstant, fittedRelaxation);
        MechanicalModelInput<TConstitutiveParameters> evaluationInput = combinedBaseInput with { ConstitutiveParameters = fullParameters };

        double[] observed = combinedSegment.ExperimentalStress;
        double[] times = combinedSegment.TimePoints;
        double sumObserved = 0.0;
        double rss = 0.0;
        for (int i = 0; i < times.Length; i++)
        {
            sumObserved += observed[i];
            double predicted = mechanicalModelCalculator.CalculateStress(evaluationInput, times[i]);
            double residual = observed[i] - predicted;
            rss += residual * residual;
        }

        double mean = observed.Length > 0 ? sumObserved / observed.Length : 0.0;
        double tss = 0.0;
        for (int i = 0; i < observed.Length; i++)
        {
            double deviation = observed[i] - mean;
            tss += deviation * deviation;
        }

        double rSquared = tss == 0.0 ? (rss == 0.0 ? 1.0 : 0.0) : 1.0 - (rss / tss);
        return (rSquared, rss);
    }

    private CurveFitOutput FitStage(CurveFitInput stageInput, bool isWarmStarted)
    {
        if (!isWarmStarted)
            return curveFitter.Fit(stageInput);

        CurveFitOutput? standardOutput = null;
        int standardIterations = 0;

        // Warm-started stages already lie near the optimum; try fast local polish (Standard) first
        // and fall back to Automatic global search only when TargetRSquared is not yet met or Standard fails.
        try
        {
            CurveFitInput polishInput = stageInput with { Profile = CurveFitProfile.Standard };
            CurveFitOutput candidateOutput = curveFitter.Fit(polishInput);
            standardIterations = candidateOutput.Iterations;
            standardOutput = candidateOutput;

            if (candidateOutput.RSquared >= TargetRSquared)
                return candidateOutput;
        }
        catch (Exception)
        {
            // Fall through to Automatic solver when warm-started local polish fails.
        }

        CurveFitOutput automaticOutput = curveFitter.Fit(stageInput with { Profile = CurveFitProfile.Automatic });
        CurveFitOutput bestOutput = standardOutput is not null && standardOutput.RSquared >= automaticOutput.RSquared ? standardOutput : automaticOutput;
        return bestOutput with { Iterations = standardIterations + automaticOutput.Iterations };
    }

    private CycleFitResult RefineSequentialExtrapolationIfNeeded(CurveSegment[] cycle, CurveSegment combinedSegment, MechanicalModelInput<TConstitutiveParameters> combinedBaseInput, double[] relaxationLower, double[] relaxationUpper, CycleFitResult best, CancellationToken cancellationToken)
    {
        if (best.RSquared >= TargetRSquared)
            return best;

        int postRampOffset = cycle[0].TimePoints.Length;
        double[] postRampTimes = combinedSegment.TimePoints[postRampOffset..];
        double[] postRampStresses = combinedSegment.ExperimentalStress[postRampOffset..];

        // Level 1a: When Descent/Recovery exist, include all post-ramp segments in G fitting so G sees unloading/recovery memory.
        if (cycle.Length > 2)
        {
            best = RefineRelaxation(best);
            if (best.RSquared >= TargetRSquared)
                return best;
        }

        // Level 1b: Re-fit elastic (A, B) across the full cycle under ConsiderWithoutViscoelasticEffect with G frozen.
        TReducedRelaxationFunction fixedRelaxation = CreateReducedRelaxationFunction(best.RelaxationValues);
        best = TryRefineStep(
            combinedSegment,
            combinedBaseInput,
            combinedSegment.TimePoints,
            combinedSegment.ExperimentalStress,
            parameters => CreateConstitutiveParameters(parameters[0], parameters[1], fixedRelaxation),
            RampLowerBounds,
            RampUpperBounds,
            [best.ElasticStressCi.Value, best.ElasticPowerCi.Value],
            static (output, prev) => (output.ConfidenceIntervals[0], output.ConfidenceIntervals[1], prev.RelaxationValues, prev.RelaxationCis, prev.RelaxationStartIndex),
            best,
            cancellationToken,
            out bool elasticImproved);

        if (best.RSquared >= TargetRSquared)
            return best;

        // Level 1c: Complete coordinate alternation by refining G after (A, B) improved.
        if (elasticImproved)
        {
            best = RefineRelaxation(best);
            if (best.RSquared >= TargetRSquared)
                return best;
        }

        // Level 2: Joint polish of (A, B, G) across the full cycle under ConsiderWithoutViscoelasticEffect.
        double[] jointLower = [.. RampLowerBounds, .. relaxationLower];
        double[] jointUpper = [.. RampUpperBounds, .. relaxationUpper];
        return TryRefineStep(
            combinedSegment,
            combinedBaseInput,
            combinedSegment.TimePoints,
            combinedSegment.ExperimentalStress,
            CreateFullConstitutiveParameters,
            jointLower,
            jointUpper,
            [best.ElasticStressCi.Value, best.ElasticPowerCi.Value, .. best.RelaxationValues],
            static (output, _) => (output.ConfidenceIntervals[0], output.ConfidenceIntervals[1], [.. output.ConfidenceIntervals.Skip(2).Select(static ci => ci.Value)], output.ConfidenceIntervals, 2),
            best,
            cancellationToken,
            out _);

        CycleFitResult RefineRelaxation(CycleFitResult current)
        {
            double elasticA = current.ElasticStressCi.Value;
            double elasticB = current.ElasticPowerCi.Value;
            return TryRefineStep(
                combinedSegment,
                combinedBaseInput,
                postRampTimes,
                postRampStresses,
                parameters => CreateConstitutiveParameters(elasticA, elasticB, CreateReducedRelaxationFunction(parameters)),
                relaxationLower,
                relaxationUpper,
                current.RelaxationValues,
                static (output, prev) => (prev.ElasticStressCi, prev.ElasticPowerCi, output.OptimizedParameters, output.ConfidenceIntervals, 0),
                current,
                cancellationToken,
                out _);
        }
    }

    private CycleFitResult TryRefineStep(
        CurveSegment combinedSegment,
        MechanicalModelInput<TConstitutiveParameters> combinedBaseInput,
        double[] independentTimes,
        double[] dependentStress,
        Func<double[], TConstitutiveParameters> buildParameters,
        double[] lowerBounds,
        double[] upperBounds,
        double[] initialParameters,
        Func<CurveFitOutput, CycleFitResult, (ParameterConfidenceInterval ElasticStressCi, ParameterConfidenceInterval ElasticPowerCi, double[] RelaxationValues, IReadOnlyList<ParameterConfidenceInterval> RelaxationCis, int StartIndex)> extractCandidate,
        CycleFitResult best,
        CancellationToken cancellationToken,
        out bool improved)
    {
        improved = false;
        cancellationToken.ThrowIfCancellationRequested();

        CurveFitInput input = CreateFitInput(
            independentTimes,
            dependentStress,
            CreateModelEvaluator(combinedBaseInput, buildParameters, mechanicalModelCalculator.CalculateStress),
            lowerBounds,
            upperBounds,
            Clamp(initialParameters, lowerBounds, upperBounds));

        CurveFitOutput candidate;
        try
        {
            candidate = FitStage(input, isWarmStarted: true);
        }
        catch (Exception)
        {
            return best;
        }

        int updatedIterations = best.TotalIterations + candidate.Iterations;
        (ParameterConfidenceInterval elasticA, ParameterConfidenceInterval elasticB, double[] relaxationValues, IReadOnlyList<ParameterConfidenceInterval> relaxationCis, int startIndex) = extractCandidate(candidate, best);
        (double rSquared, double rss) = EvaluateFullCycleFit(combinedBaseInput, combinedSegment, elasticA.Value, elasticB.Value, relaxationValues);
        if (rSquared <= best.RSquared)
            return best with { TotalIterations = updatedIterations };

        improved = true;
        return new(elasticA, elasticB, relaxationValues, relaxationCis, startIndex, rSquared, rss, updatedIterations);
    }

    // Cache candidate parameters and MechanicalModelInput across grid points evaluated for the same solver step.
    private static Func<double[], double[], double> CreateModelEvaluator(MechanicalModelInput<TConstitutiveParameters> baseInput, Func<double[], TConstitutiveParameters> buildParameters, Func<MechanicalModelInput<TConstitutiveParameters>, double, double> evaluate)
    {
        double[]? cachedParams = null;
        MechanicalModelInput<TConstitutiveParameters>? cachedInput = null;

        return (parameters, xValues) =>
        {
            if (cachedInput is null || cachedParams is null || !parameters.AsSpan().SequenceEqual(cachedParams))
            {
                cachedParams = (double[])parameters.Clone();
                TConstitutiveParameters candidate = buildParameters(cachedParams);
                cachedInput = baseInput with { ConstitutiveParameters = candidate };
            }

            return evaluate(cachedInput, xValues[0]);
        };
    }

    private MechanicalModelCurveFitOutput CreateQuasiLinearOutput(CurveSegment[] cycle, CurveSegment combinedSegment, RampTimeConsideration rampTimeConsideration, CycleFitResult result)
    {
        TReducedRelaxationFunction fittedRelaxation = CreateReducedRelaxationFunction(result.RelaxationValues);
        TConstitutiveParameters constitutiveParameters = CreateConstitutiveParameters(result.ElasticStressCi.Value, result.ElasticPowerCi.Value, fittedRelaxation);

        List<MechanicalModelParameterConfidenceInterval> confidenceIntervals =
        [
            new(result.ElasticStressCi, nameof(QuasiLinearConstitutiveParameters<TReducedRelaxationFunction>.ElasticStressConstant)),
            new(result.ElasticPowerCi, nameof(QuasiLinearConstitutiveParameters<TReducedRelaxationFunction>.ElasticPowerConstant))
        ];

        foreach (MechanicalModelParameterConfidenceInterval relCi in BuildRelaxationConfidenceIntervals(result.RelaxationCis, result.RelaxationStartIndex))
            confidenceIntervals.Add(relCi with { Index = confidenceIntervals.Count });

        AcceptedRange acceptedStrainRange = new(combinedSegment.ExperimentalStrain.Min(), combinedSegment.ExperimentalStrain.Max());
        return CreateCurveFitOutput(cycle, confidenceIntervals, constitutiveParameters, acceptedStrainRange, rampTimeConsideration, result.RSquared, result.Rss, result.TotalIterations);
    }

    // Build progressive temporal grids (1000x -> 100x -> 10x -> 1x of minimum positive dt)
    // so expensive hereditary integration starts on compact grids before polishing at full resolution.
    private static List<CurveSegment[]> BuildCoarseToFineStages(CurveSegment[] cycle)
    {
        int fullPointCount = cycle.Sum(static s => s.TimePoints.Length);
        double minDt = double.PositiveInfinity;
        foreach (CurveSegment segment in cycle)
        {
            for (int i = 1; i < segment.TimePoints.Length; i++)
            {
                double dt = segment.TimePoints[i] - segment.TimePoints[i - 1];
                if (dt > 0.0 && dt < minDt)
                    minDt = dt;
            }
        }

        List<CurveSegment[]> stages = [];
        if (double.IsFinite(minDt))
        {
            int previousPointCount = 0;
            foreach (double scale in CoarseTimeStepScales)
            {
                double scaledDt = minDt * scale;
                CurveSegment[] downsampled = Array.ConvertAll(cycle, segment => DownsampleSegment(segment, scaledDt));
                int stagePointCount = downsampled.Sum(static s => s.TimePoints.Length);
                if (stagePointCount > previousPointCount && stagePointCount < fullPointCount)
                {
                    stages.Add(downsampled);
                    previousPointCount = stagePointCount;
                }
            }
        }

        stages.Add(cycle);
        return stages;
    }

    private static CurveSegment DownsampleSegment(CurveSegment segment, double stepDt)
    {
        int length = segment.TimePoints.Length;
        if (length <= MinPointsPerStageSegment || stepDt <= 0.0)
            return segment;

        SortedSet<int> indices = [0, length - 1];
        int lastSelected = 0;
        for (int i = 1; i < length - 1; i++)
        {
            double delta = segment.TimePoints[i] - segment.TimePoints[lastSelected];
            if (delta >= stepDt)
            {
                indices.Add(i);
                lastSelected = i;
            }
        }

        // Preserve at least MinPointsPerStageSegment points (including start and end) using index spacing so fast initial decay stays represented.
        if (indices.Count < MinPointsPerStageSegment)
        {
            double indexStep = (double)(length - 1) / (MinPointsPerStageSegment - 1);
            for (int k = 1; k < MinPointsPerStageSegment - 1; k++)
            {
                double rawIndex = Math.Round(k * indexStep);
                int clampedIndex = Math.Clamp((int)rawIndex, 0, length - 1);
                indices.Add(clampedIndex);
            }
        }

        if (indices.Count >= length)
            return segment;

        int[] idx = [.. indices];
        return segment with
        {
            TimePoints = Array.ConvertAll(idx, i => segment.TimePoints[i]),
            ExperimentalStrain = Array.ConvertAll(idx, i => segment.ExperimentalStrain[i]),
            ExperimentalStress = Array.ConvertAll(idx, i => segment.ExperimentalStress[i])
        };
    }

    private static double[] Clamp(double[] source, double[] lowerBounds, double[] upperBounds)
    {
        double[] clamped = new double[source.Length];
        for (int i = 0; i < source.Length; i++)
            clamped[i] = Math.Clamp(source[i], lowerBounds[i], upperBounds[i]);

        return clamped;
    }

    // Warm-start elastic constants A*(e^(B*ε) - 1) on Ramp:
    // eliminate A via ratio (e^(B*ε_end) - 1)/(e^(B*ε_mid) - 1) = σ_end/σ_mid using 40-step bisection on B,
    // then project A via 1D ordinary least squares across all ramp points.
    private static double[] EstimateRampInitialParameters(CurveSegment ramp)
    {
        double initialPower = EstimateRampInitialPower(ramp);
        double numerator = 0.0;
        double denominator = 0.0;
        for (int i = 0; i < ramp.ExperimentalStrain.Length; i++)
        {
            double exponent = Math.Exp(initialPower * ramp.ExperimentalStrain[i]);
            double basis = exponent - 1.0;
            numerator += ramp.ExperimentalStress[i] * basis;
            denominator += basis * basis;
        }

        double initialStressConstant = denominator > 0.0
            ? Math.Clamp(numerator / denominator, RampLowerBounds[0], RampUpperBounds[0])
            : 1.0;

        return [initialStressConstant, initialPower];
    }

    private static double EstimateRampInitialPower(CurveSegment ramp)
    {
        int pointCount = ramp.ExperimentalStrain.Length;
        int refIndex = pointCount > 2 ? pointCount / 2 : 0;
        double eps0 = ramp.ExperimentalStrain[refIndex];
        double stress0 = ramp.ExperimentalStress[refIndex];
        double epsEnd = ramp.ExperimentalStrain[^1];
        double stressEnd = ramp.ExperimentalStress[^1];

        if (eps0 <= 0.0 || epsEnd <= eps0 || stress0 <= 0.0 || (stressEnd / stress0) <= (epsEnd / eps0))
            return 1.0;

        double targetRatio = stressEnd / stress0;
        double low = 1.0;
        double high = 100.0;
        static double Ratio(double power, double upperStrain, double lowerStrain)
        {
            double upper = Math.Exp(power * upperStrain);
            double lower = Math.Exp(power * lowerStrain);
            return (upper - 1.0) / (lower - 1.0);
        }

        double lowRatio = Ratio(low, epsEnd, eps0);
        if (targetRatio <= lowRatio)
            return low;

        double highRatio = Ratio(high, epsEnd, eps0);
        if (targetRatio >= highRatio)
            return high;

        for (int iteration = 0; iteration < 40; iteration++)
        {
            double mid = 0.5 * (low + high);
            double midRatio = Ratio(mid, epsEnd, eps0);
            if (midRatio < targetRatio)
                low = mid;
            else
                high = mid;
        }

        return 0.5 * (low + high);
    }

    private readonly record struct CycleFitResult(
        ParameterConfidenceInterval ElasticStressCi,
        ParameterConfidenceInterval ElasticPowerCi,
        double[] RelaxationValues,
        IReadOnlyList<ParameterConfidenceInterval> RelaxationCis,
        int RelaxationStartIndex,
        double RSquared,
        double Rss,
        int TotalIterations);
}
