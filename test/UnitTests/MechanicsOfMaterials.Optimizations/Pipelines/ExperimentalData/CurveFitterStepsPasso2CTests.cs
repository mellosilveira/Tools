using MelloSilveiraTools.Core.Providers;
using MelloSilveiraTools.Core.Providers.Dynamics;
using MelloSilveiraTools.Mathematics.Factories.Functions;
using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.NumericalMethods.Differentiations;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.NonLinear.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.NonLinear.Schapery;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.Fung;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.SimplifiedFung;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.NonLinear.Schapery;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.MathematicalFunctions;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Fung;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace UnitTests.MechanicsOfMaterials.Optimizations.Pipelines.ExperimentalData;

/// <summary>
/// Unit tests verifying the simplified curve fitting rules across Maxwell, Fung, SimplifiedFung, Schapery, and MSM steps.
/// </summary>
public sealed class CurveFitterStepsPasso2CTests
{
    private readonly SimpsonRuleIntegration _integration = new();
    private readonly GaussLegendreIntegration _gaussLegendre = new();
    private readonly Differentiation _differentiation = new();
    private readonly MechanicalParameterConverter _converter = new();
    private readonly BrentMethod _rootFinding = new(NullLogger<BrentMethod>.Instance);
    private readonly GoodnessOfFitCalculator _goodnessOfFitCalculator = new();
    private readonly FunctionFactory _functionFactory = new();
    private readonly AlglibCurveFitter _alglib = new(NullLogger<AlglibCurveFitter>.Instance, new CurveFitterSettings { Seed = 42 });
    private readonly MathNetCurveFitter _mathNet = new();

    private FunctionCurveFitterFactory CreateFunctionCurveFitterFactory()
    {
        ServiceCollection services = new();
        services.AddKeyedSingleton<IFunctionCurveFitter>(FunctionType.Logarithmic, (_, _) => new LogarithmicCurveFitter(_mathNet));
        services.AddKeyedSingleton<IFunctionCurveFitter>(FunctionType.Exponential, (_, _) => new ExponentialCurveFitter(_mathNet));
        services.AddKeyedSingleton<IFunctionCurveFitter>(FunctionType.Polynomial, (_, _) => new PolynomialCurveFitter(_mathNet));
        ServiceProvider provider = services.BuildServiceProvider();
        return new FunctionCurveFitterFactory(new ServiceLocator(new InMemoryDynamicServiceProvider(provider), provider));
    }

    private static CurveSegment CreateTerminalSegment() => new()
    {
        Type = SegmentType.Unknown,
        TimePoints = [],
        ExperimentalStrain = [],
        ExperimentalStress = []
    };

    private static async Task<List<MechanicalModelCurveFitOutput>> RunSequenceAsync(
        IMechanicalModelCurveFitterStep step,
        params CurveSegment[] segments)
    {
        List<MechanicalModelCurveFitOutput> outputs = [];
        foreach (CurveSegment segment in segments)
        {
            await foreach (MechanicalModelCurveFitOutput item in step.ExecuteAsync(segment))
                outputs.Add(item);
        }

        await foreach (MechanicalModelCurveFitOutput item in step.ExecuteAsync(CreateTerminalSegment()))
            outputs.Add(item);

        return outputs;
    }

    private static void AssertValidMetricsAndMetadata(MechanicalModelCurveFitOutput output, double minRSquared)
    {
        Assert.True(double.IsFinite(output.RSquared));
        Assert.True(output.RSquared >= minRSquared, $"Expected R² >= {minRSquared}, got {output.RSquared:F4}.");
        Assert.True(double.IsFinite(output.GoodnessOfFit.AdjustedRSquared));
        Assert.True(double.IsFinite(output.GoodnessOfFit.RootMeanSquaredError) && output.GoodnessOfFit.RootMeanSquaredError >= 0.0);
        Assert.True(double.IsFinite(output.GoodnessOfFit.Aic));
        Assert.True(double.IsFinite(output.GoodnessOfFit.Bic));
        Assert.True(output.GoodnessOfFit.SampleCount > 0);
        Assert.True(output.GoodnessOfFit.ParameterCount > 0);
    }

    /// <summary>
    /// Verifies MaxwellCurveFitterStep uses Disregard for [Ramp] and [Relaxation], and ConsiderWithViscoelasticEffect for coupled cycles.
    /// </summary>
    [Fact]
    public async Task MaxwellCurveFitterStep_FitsRampDisregardRelaxationAndCoupledCycles()
    {
        MaxwellModelCalculator calculator = new(_integration, _converter, _rootFinding);
        const double trueStiffness = 200.0;
        const double trueViscosity = 1000.0;
        double tau = trueViscosity / trueStiffness;
        const double maxStrain = 0.05;
        const double rampDuration = 1.0;
        double strainRate = maxStrain / rampDuration;

        // 1. Ramp-only (Rule 2a: Disregard global equation sigma(t) = mu * exp(-t/tau) * eps(t))
        int rampCount = 15;
        double[] disregardRampTimes = new double[rampCount];
        double[] disregardRampStrains = new double[rampCount];
        double[] disregardRampStresses = new double[rampCount];
        for (int i = 0; i < rampCount; i++)
        {
            double t = rampDuration * i / (rampCount - 1);
            disregardRampTimes[i] = t;
            disregardRampStrains[i] = strainRate * t;
            disregardRampStresses[i] = trueStiffness * Math.Exp(-t / tau) * disregardRampStrains[i];
        }

        CurveSegment disregardRampSegment = new()
        {
            Type = SegmentType.Ramp,
            TimePoints = disregardRampTimes,
            ExperimentalStrain = disregardRampStrains,
            ExperimentalStress = disregardRampStresses
        };

        await using MaxwellCurveFitterStep rampStep = new(calculator, _alglib, _goodnessOfFitCalculator, [SegmentType.Ramp], 0.99);
        List<MechanicalModelCurveFitOutput> rampOutputs = await RunSequenceAsync(rampStep, disregardRampSegment);
        MechanicalModelCurveFitOutput rampFit = Assert.Single(rampOutputs);
        Assert.Equal(RampTimeConsideration.Disregard, rampFit.RampTimeConsideration);
        AssertValidMetricsAndMetadata(rampFit, 0.98);
        MaxwellConstitutiveParameters rampParams = Assert.IsType<MaxwellConstitutiveParameters>(rampFit.ConstitutiveParameters);
        Assert.InRange(rampParams.Stiffness, 195.0, 205.0);

        // 2. Coupled [Ramp, Relaxation] and [Ramp, Relaxation, Descent] (Rule 2b: ConsiderWithViscoelasticEffect)
        double[] coupledRampStresses = new double[rampCount];
        for (int i = 0; i < rampCount; i++)
        {
            double t = disregardRampTimes[i];
            coupledRampStresses[i] = trueViscosity * strainRate * (1.0 - Math.Exp(-t / tau));
        }

        CurveSegment rampSegment = disregardRampSegment with { ExperimentalStress = coupledRampStresses };

        int relaxCount = 15;
        double[] relaxTimes = new double[relaxCount];
        double[] relaxStrains = new double[relaxCount];
        double[] relaxStresses = new double[relaxCount];
        double endRampStress = coupledRampStresses[^1];
        for (int i = 0; i < relaxCount; i++)
        {
            double tHold = 0.5 + (10.0 * i / (relaxCount - 1));
            relaxTimes[i] = rampDuration + tHold;
            relaxStrains[i] = maxStrain;
            relaxStresses[i] = endRampStress * Math.Exp(-tHold / tau);
        }

        CurveSegment relaxSegment = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = relaxTimes,
            ExperimentalStrain = relaxStrains,
            ExperimentalStress = relaxStresses
        };

        await using MaxwellCurveFitterStep coupledStep = new(calculator, _alglib, _goodnessOfFitCalculator, [SegmentType.Ramp, SegmentType.Relaxation], 0.99);
        List<MechanicalModelCurveFitOutput> coupledOutputs = await RunSequenceAsync(coupledStep, rampSegment, relaxSegment);
        MechanicalModelCurveFitOutput coupledFit = Assert.Single(coupledOutputs);
        Assert.Equal(RampTimeConsideration.ConsiderWithViscoelasticEffect, coupledFit.RampTimeConsideration);
        Assert.Equal(2, coupledFit.CurveSegments.Count);
        AssertValidMetricsAndMetadata(coupledFit, 0.98);

        // 3. Standalone [Relaxation] (Rule 2b without Ramp: Disregard)
        double[] standaloneRelaxStresses = [.. relaxTimes.Select(t => trueStiffness * maxStrain * Math.Exp(-(t - relaxTimes[0]) / tau))];
        CurveSegment standaloneRelax = relaxSegment with { ExperimentalStress = standaloneRelaxStresses };
        await using MaxwellCurveFitterStep relaxOnlyStep = new(calculator, _alglib, _goodnessOfFitCalculator, [SegmentType.Relaxation], 0.99);
        List<MechanicalModelCurveFitOutput> relaxOutputs = await RunSequenceAsync(relaxOnlyStep, standaloneRelax);
        MechanicalModelCurveFitOutput relaxFit = Assert.Single(relaxOutputs);
        Assert.Equal(RampTimeConsideration.Disregard, relaxFit.RampTimeConsideration);
        AssertValidMetricsAndMetadata(relaxFit, 0.99);
    }

    /// <summary>
    /// Verifies QLV steps (FungCurveFitterStep and SimplifiedFungCurveFitterStep) support
    /// [Ramp, Relaxation] (ConsiderWithoutViscoelasticEffect sequential + ConsiderWithViscoelasticEffect global)
    /// and multi-phase [Ramp, Relaxation, Descent] / [Ramp, Relaxation, Descent, Recovery] (global equation).
    /// </summary>
    [Fact]
    public async Task QuasiLinearSteps_FitCoupledAndMultiPhaseCycles()
    {
        FungModelCalculator fungCalc = new(_integration, _differentiation, _converter, _rootFinding);
        SimplifiedFungModelCalculator simplifiedCalc = new(_integration, _differentiation, _converter, _rootFinding);

        int rampCount = 12;
        double[] rampT = new double[rampCount];
        double[] rampEps = new double[rampCount];
        for (int i = 0; i < rampCount; i++)
        {
            rampT[i] = i * 0.1;
            rampEps[i] = 0.05 * i / (rampCount - 1);
        }

        const double cTrue = 2.0;
        const double aTrue = 12.0;
        double[] elasticRampStress = [.. rampEps.Select(eps => cTrue * (Math.Exp(aTrue * eps) - 1.0))];

        CurveSegment ramp = new() { Type = SegmentType.Ramp, TimePoints = rampT, ExperimentalStrain = rampEps, ExperimentalStress = elasticRampStress };
        CurveSegment relax = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = [rampT[^1] + 0.5, rampT[^1] + 2.0, rampT[^1] + 5.0, rampT[^1] + 10.0],
            ExperimentalStrain = [0.05, 0.05, 0.05, 0.05],
            ExperimentalStress = [elasticRampStress[^1] * 0.95, elasticRampStress[^1] * 0.85, elasticRampStress[^1] * 0.75, elasticRampStress[^1] * 0.68]
        };
        CurveSegment descent = new()
        {
            Type = SegmentType.Descent,
            TimePoints = [rampT[^1] + 10.5, rampT[^1] + 11.0],
            ExperimentalStrain = [0.025, 0.0],
            ExperimentalStress = [elasticRampStress[^1] * 0.30, 0.0]
        };
        CurveSegment recovery = new()
        {
            Type = SegmentType.Recovery,
            TimePoints = [rampT[^1] + 12.0, rampT[^1] + 14.0],
            ExperimentalStrain = [0.0, 0.0],
            ExperimentalStress = [0.0, 0.0]
        };

        // 1. Fung [Ramp, Relaxation] (mocked fast ICurveFitter verifying sequential a->b Without + global With)
        Mock<ICurveFitter> mockQlvFitter = new();
        mockQlvFitter.Setup(f => f.Fit(It.IsAny<CurveFitInput>()))
            .Returns((CurveFitInput inp) =>
            {
                _ = inp.Calculate(inp.InitialParameters, inp.IndependentVariables[0]);
                _ = inp.ValidateParameters?.Invoke(inp.InitialParameters);
                List<ParameterConfidenceInterval> cis = [.. inp.InitialParameters.Select((v, idx) => new ParameterConfidenceInterval(idx, v, v * 0.9, v * 1.1, 0.01, 0.95))];
                return new CurveFitOutput(cis, 0.005, 0.98, 6);
            });

        await using FungCurveFitterStep fungCoupledStep = new(fungCalc, mockQlvFitter.Object, _goodnessOfFitCalculator, [SegmentType.Ramp, SegmentType.Relaxation], 0.95);
        List<MechanicalModelCurveFitOutput> fungCoupled = await RunSequenceAsync(fungCoupledStep, ramp, relax);
        Assert.Equal(2, fungCoupled.Count);
        Assert.Contains(fungCoupled, static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithoutViscoelasticEffect);
        Assert.Contains(fungCoupled, static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithViscoelasticEffect);
        Assert.All(fungCoupled, static o => AssertValidMetricsAndMetadata(o, 0.95));

        // 2. Fung [Ramp, Relaxation, Descent] -> single global output (ConsiderWithViscoelasticEffect)
        await using FungCurveFitterStep fungDescentStep = new(fungCalc, mockQlvFitter.Object, _goodnessOfFitCalculator, [SegmentType.Ramp, SegmentType.Relaxation, SegmentType.Descent], 0.95);
        List<MechanicalModelCurveFitOutput> fungDescent = await RunSequenceAsync(fungDescentStep, ramp, relax, descent);
        MechanicalModelCurveFitOutput descentFit = Assert.Single(fungDescent);
        Assert.Equal(RampTimeConsideration.ConsiderWithViscoelasticEffect, descentFit.RampTimeConsideration);
        Assert.Equal(3, descentFit.CurveSegments.Count);
        AssertValidMetricsAndMetadata(descentFit, 0.95);

        // 3. SimplifiedFung [Ramp, Relaxation] and [Ramp, Relaxation, Descent, Recovery]
        await using SimplifiedFungCurveFitterStep simpCoupledStep = new(simplifiedCalc, mockQlvFitter.Object, _goodnessOfFitCalculator, [SegmentType.Ramp, SegmentType.Relaxation], 0.95);
        List<MechanicalModelCurveFitOutput> simpCoupled = await RunSequenceAsync(simpCoupledStep, ramp, relax);
        Assert.Equal(2, simpCoupled.Count);
        Assert.All(simpCoupled, static o => Assert.Equal(9, o.ConfidenceIntervals.Count));

        await using SimplifiedFungCurveFitterStep simpRecoveryStep = new(simplifiedCalc, mockQlvFitter.Object, _goodnessOfFitCalculator, [SegmentType.Ramp, SegmentType.Relaxation, SegmentType.Descent, SegmentType.Recovery], 0.95);
        List<MechanicalModelCurveFitOutput> simpRecovery = await RunSequenceAsync(simpRecoveryStep, ramp, relax, descent, recovery);
        MechanicalModelCurveFitOutput recoveryFit = Assert.Single(simpRecovery);
        Assert.Equal(RampTimeConsideration.ConsiderWithViscoelasticEffect, recoveryFit.RampTimeConsideration);
        Assert.Equal(4, recoveryFit.CurveSegments.Count);
        Assert.Equal(9, recoveryFit.ConfidenceIntervals.Count);
    }

    /// <summary>
    /// Verifies SchaperyCurveFitterStep uses Disregard excluding t = 0 for [Ramp], and ConsiderWithViscoelasticEffect for coupled cycles.
    /// </summary>
    [Fact]
    public async Task SchaperyCurveFitterStep_FitsRampDisregardAndCoupledSegments()
    {
        SchaperyModelCalculator calculator = new(_gaussLegendre, _differentiation, _converter, _rootFinding);
        FunctionCurveFitterFactory functionCurveFitterFactory = CreateFunctionCurveFitterFactory();

        SchaperyConstitutiveParameters trueParams = new()
        {
            Ge = 12.0,
            TransientRelaxationFunction = new PowerLaw([3.0, 0.08]),
            He = new ConstantFunction(1.0),
            H1 = new ConstantFunction(1.0),
            H2 = new ConstantFunction(1.0)
        };

        int rampCount = 11;
        double[] rampT = new double[rampCount];
        double[] rampEps = new double[rampCount];
        for (int i = 0; i < rampCount; i++)
        {
            rampT[i] = i * 0.1;
            rampEps[i] = 0.04 * i / (rampCount - 1);
        }

        // 1. Ramp-only (Rule 2a: Disregard with t = 0 point excluded)
        double[] disregardRampStress = new double[rampCount];
        for (int i = 1; i < rampCount; i++)
            disregardRampStress[i] = rampEps[i] * (trueParams.Ge + trueParams.TransientRelaxationFunction.Calculate(rampT[i]));

        CurveSegment disregardRamp = new() { Type = SegmentType.Ramp, TimePoints = rampT, ExperimentalStrain = rampEps, ExperimentalStress = disregardRampStress };

        await using SchaperyCurveFitterStep rampStep = new(
            NullLogger<SchaperyCurveFitterStep>.Instance,
            calculator,
            _alglib,
            _goodnessOfFitCalculator,
            [SegmentType.Ramp],
            _functionFactory,
            functionCurveFitterFactory,
            0.98);

        List<MechanicalModelCurveFitOutput> rampOutputs = await RunSequenceAsync(rampStep, disregardRamp);
        MechanicalModelCurveFitOutput rampFit = Assert.Single(rampOutputs);
        Assert.Equal(RampTimeConsideration.Disregard, rampFit.RampTimeConsideration);
        Assert.Equal(rampCount - 1, rampFit.GoodnessOfFit.SampleCount);
        AssertValidMetricsAndMetadata(rampFit, 0.95);

        // 2. Coupled [Ramp, Relaxation] (Rule 2b: ConsiderWithViscoelasticEffect)
        CurveSegment rampTemplate = new() { Type = SegmentType.Ramp, TimePoints = rampT, ExperimentalStrain = rampEps, ExperimentalStress = new double[rampCount] };
        MechanicalModelInput<SchaperyConstitutiveParameters> rampModelInput = CreateSchaperyEvalInput(rampTemplate, RampTimeConsideration.ConsiderWithViscoelasticEffect, rampT[^1], trueParams);
        double[] rampStress = EvaluateStressArray(calculator, rampModelInput, rampT);
        Assert.All(rampStress, static s => Assert.True(double.IsFinite(s)));
        CurveSegment ramp = rampTemplate with { ExperimentalStress = rampStress };

        int relaxCount = 10;
        double[] relaxT = new double[relaxCount];
        double[] relaxEps = new double[relaxCount];
        double[] relaxSig = new double[relaxCount];
        for (int i = 0; i < relaxCount; i++)
        {
            double tAbs = rampT[^1] + 0.5 + (i * 0.5);
            relaxT[i] = tAbs;
            relaxEps[i] = 0.04;
            relaxSig[i] = 0.04 * (trueParams.Ge + trueParams.TransientRelaxationFunction.Calculate(tAbs));
        }

        CurveSegment relax = new() { Type = SegmentType.Relaxation, TimePoints = relaxT, ExperimentalStrain = relaxEps, ExperimentalStress = relaxSig };

        await using SchaperyCurveFitterStep coupledStep = new(
            NullLogger<SchaperyCurveFitterStep>.Instance,
            calculator,
            _alglib,
            _goodnessOfFitCalculator,
            [SegmentType.Ramp, SegmentType.Relaxation],
            _functionFactory,
            functionCurveFitterFactory,
            0.95);

        List<MechanicalModelCurveFitOutput> coupledOutputs = await RunSequenceAsync(coupledStep, ramp, relax);
        MechanicalModelCurveFitOutput coupledFit = Assert.Single(coupledOutputs);
        Assert.Equal(RampTimeConsideration.ConsiderWithViscoelasticEffect, coupledFit.RampTimeConsideration);
        Assert.True(double.IsFinite(coupledFit.RSquared) && coupledFit.RSquared >= 0.90);
    }

    /// <summary>
    /// Verifies ModifiedSuperpositionMethodCurveFitterStep across multi-strain Relaxation, Ramp-only (Disregard excluding t=0), and coupled [Ramp, Relaxation].
    /// </summary>
    [Fact]
    public async Task ModifiedSuperpositionMethodCurveFitterStep_FitsRelaxationRampAndCoupled()
    {
        ModifiedSuperpositionMethodCalculator calculator = new(_gaussLegendre, _converter, _rootFinding);
        FunctionCurveFitterFactory functionCurveFitterFactory = CreateFunctionCurveFitterFactory();

        // 1. Multi-strain Relaxation (3%, 4%, 5%)
        double[] strains = [0.03, 0.04, 0.05];
        CurveSegment[] relaxSegments = new CurveSegment[strains.Length];
        for (int s = 0; s < strains.Length; s++)
        {
            double eps = strains[s];
            double aTrue = 20.0 + (200.0 * eps);
            double bTrue = -0.05 - (0.5 * eps);

            double[] times = [1.0, 2.0, 5.0, 10.0, 20.0, 50.0];
            double[] epsArr = new double[times.Length];
            double[] sigArr = new double[times.Length];
            for (int k = 0; k < times.Length; k++)
            {
                epsArr[k] = eps;
                sigArr[k] = aTrue * Math.Pow(times[k], bTrue) * eps;
            }

            relaxSegments[s] = new CurveSegment { Type = SegmentType.Relaxation, TimePoints = times, ExperimentalStrain = epsArr, ExperimentalStress = sigArr };
        }

        await using ModifiedSuperpositionMethodCurveFitterStep relaxStep = new(
            NullLogger<ModifiedSuperpositionMethodCurveFitterStep>.Instance,
            calculator,
            _alglib,
            _goodnessOfFitCalculator,
            [SegmentType.Relaxation],
            _functionFactory,
            functionCurveFitterFactory,
            0.98);

        List<MechanicalModelCurveFitOutput> relaxOutputs = await RunSequenceAsync(relaxStep, relaxSegments);
        Assert.Equal(4, relaxOutputs.Count);
        MechanicalModelCurveFitOutput consolidated = relaxOutputs[^1];
        Assert.Equal(RampTimeConsideration.Disregard, consolidated.RampTimeConsideration);
        AssertValidMetricsAndMetadata(consolidated, 0.95);
        ModifiedSuperpositionMethodConstitutiveParameters msmParams = Assert.IsType<ModifiedSuperpositionMethodConstitutiveParameters>(consolidated.ConstitutiveParameters);
        Assert.NotNull(msmParams.InitialYoungModulus);
        Assert.NotNull(msmParams.StressRelaxationRate);

        // 2. Ramp-only (Rule 2a: Disregard excluding t = 0)
        int rampCount = 11;
        double[] rampT = new double[rampCount];
        double[] rampEps = new double[rampCount];
        for (int i = 0; i < rampCount; i++)
        {
            rampT[i] = i * 0.1;
            rampEps[i] = 0.04 * i / (rampCount - 1);
        }

        ModifiedSuperpositionMethodConstitutiveParameters rampTrue = new()
        {
            InitialYoungModulus = new PolynomialFunction([30.0, 150.0]),
            StressRelaxationRate = new PolynomialFunction([-0.08])
        };

        double[] disregardStress = new double[rampCount];
        for (int i = 1; i < rampCount; i++)
            disregardStress[i] = rampEps[i] * 36.0 * Math.Pow(rampT[i], -0.08);

        CurveSegment disregardRamp = new() { Type = SegmentType.Ramp, TimePoints = rampT, ExperimentalStrain = rampEps, ExperimentalStress = disregardStress };

        await using ModifiedSuperpositionMethodCurveFitterStep msmRampStep = new(
            NullLogger<ModifiedSuperpositionMethodCurveFitterStep>.Instance,
            calculator,
            _alglib,
            _goodnessOfFitCalculator,
            [SegmentType.Ramp],
            _functionFactory,
            functionCurveFitterFactory,
            0.98);

        List<MechanicalModelCurveFitOutput> msmRampOutputs = await RunSequenceAsync(msmRampStep, disregardRamp);
        MechanicalModelCurveFitOutput msmRampFit = Assert.Single(msmRampOutputs);
        Assert.Equal(RampTimeConsideration.Disregard, msmRampFit.RampTimeConsideration);
        Assert.Equal(rampCount - 1, msmRampFit.GoodnessOfFit.SampleCount);
        AssertValidMetricsAndMetadata(msmRampFit, 0.95);

        // 3. Coupled [Ramp, Relaxation] (Rule 2b: ConsiderWithViscoelasticEffect)
        CurveSegment rampTemplate = new() { Type = SegmentType.Ramp, TimePoints = rampT, ExperimentalStrain = rampEps, ExperimentalStress = new double[rampCount] };
        MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> msmRampInput = CreateMsmEvalInput(rampTemplate, RampTimeConsideration.ConsiderWithViscoelasticEffect, rampT[^1], rampTrue);
        double[] rampStress = EvaluateStressArray(calculator, msmRampInput, rampT);
        Assert.All(rampStress, static s => Assert.True(double.IsFinite(s)));
        CurveSegment ramp = rampTemplate with { ExperimentalStress = rampStress };

        int relaxCount = 10;
        double[] cRelaxT = new double[relaxCount];
        double[] cRelaxEps = new double[relaxCount];
        double[] cRelaxSig = new double[relaxCount];
        for (int i = 0; i < relaxCount; i++)
        {
            double tAbs = rampT[^1] + 0.5 + (i * 0.5);
            cRelaxT[i] = tAbs;
            cRelaxEps[i] = 0.04;
            cRelaxSig[i] = 0.04 * rampTrue.InitialYoungModulus!.Calculate(0.04) * Math.Pow(tAbs, rampTrue.StressRelaxationRate!.Calculate(0.04));
        }

        CurveSegment coupledRelax = new() { Type = SegmentType.Relaxation, TimePoints = cRelaxT, ExperimentalStrain = cRelaxEps, ExperimentalStress = cRelaxSig };

        await using ModifiedSuperpositionMethodCurveFitterStep msmCoupledStep = new(
            NullLogger<ModifiedSuperpositionMethodCurveFitterStep>.Instance,
            calculator,
            _alglib,
            _goodnessOfFitCalculator,
            [SegmentType.Ramp, SegmentType.Relaxation],
            _functionFactory,
            functionCurveFitterFactory,
            0.95);

        List<MechanicalModelCurveFitOutput> msmCoupled = await RunSequenceAsync(msmCoupledStep, ramp, coupledRelax);
        MechanicalModelCurveFitOutput msmCoupledFit = Assert.Single(msmCoupled);
        Assert.Equal(RampTimeConsideration.ConsiderWithViscoelasticEffect, msmCoupledFit.RampTimeConsideration);
        AssertValidMetricsAndMetadata(msmCoupledFit, 0.90);
    }

    private static double[] EvaluateStressArray<T>(
        IMechanicalModelCalculator<T> calculator,
        MechanicalModelInput<T> input,
        double[] timePoints) where T : ConstitutiveParameters
    {
        double[] values = new double[timePoints.Length];
        for (int i = 0; i < timePoints.Length; i++)
            values[i] = calculator.CalculateStress(input, timePoints[i]);
        return values;
    }

    private static MechanicalModelInput<SchaperyConstitutiveParameters> CreateSchaperyEvalInput(
        CurveSegment segment,
        RampTimeConsideration consideration,
        double rampTime,
        SchaperyConstitutiveParameters parameters)
    {
        GenericFunction strainFn = new(
            segment.TimePoints[0],
            segment.TimePoints[^1],
            t => segment.ExperimentalStrain[^1] * (t / rampTime),
            _ => segment.ExperimentalStrain[^1] / rampTime);

        return new MechanicalModelInput<SchaperyConstitutiveParameters>
        {
            MechanicalModelName = nameof(MechanicalModel.Schapery),
            AcceptedStrainRange = new AcceptedRange(segment.ExperimentalStrain[0], segment.ExperimentalStrain[^1]),
            LoadResponseRelationship = LoadResponseRelationship.StressStrain,
            ViscoelasticEffect = ViscoelasticEffect.Relaxation,
            RampTimeConsideration = consideration,
            RampTime = rampTime,
            Strain = new MechanicalParameter(segment.ExperimentalStrain[0], strainFn),
            Stress = new MechanicalParameter(segment.ExperimentalStress[0]),
            TimeStep = (segment.TimePoints[^1] - segment.TimePoints[0]) / (segment.TimePoints.Length - 1),
            ConstitutiveParameters = parameters
        };
    }

    private static MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters> CreateMsmEvalInput(
        CurveSegment segment,
        RampTimeConsideration consideration,
        double rampTime,
        ModifiedSuperpositionMethodConstitutiveParameters parameters)
    {
        GenericFunction strainFn = new(
            segment.TimePoints[0],
            segment.TimePoints[^1],
            t => segment.ExperimentalStrain[^1] * (t / rampTime),
            _ => segment.ExperimentalStrain[^1] / rampTime);

        return new MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters>
        {
            MechanicalModelName = nameof(MechanicalModel.ModifiedSuperpositionMethod),
            AcceptedStrainRange = new AcceptedRange(segment.ExperimentalStrain[0], segment.ExperimentalStrain[^1]),
            LoadResponseRelationship = LoadResponseRelationship.StressStrain,
            ViscoelasticEffect = ViscoelasticEffect.Relaxation,
            RampTimeConsideration = consideration,
            RampTime = rampTime,
            Strain = new MechanicalParameter(segment.ExperimentalStrain[0], strainFn),
            Stress = new MechanicalParameter(segment.ExperimentalStress[0]),
            TimeStep = (segment.TimePoints[^1] - segment.TimePoints[0]) / (segment.TimePoints.Length - 1),
            ConstitutiveParameters = parameters
        };
    }
}
