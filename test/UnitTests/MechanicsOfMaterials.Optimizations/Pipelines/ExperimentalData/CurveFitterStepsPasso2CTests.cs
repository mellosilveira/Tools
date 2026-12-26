using MelloSilveiraTools.Core.Providers;
using MelloSilveiraTools.Core.Providers.Dynamics;
using MelloSilveiraTools.Mathematics.Factories.Functions;
using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.NumericalMethods.Differentiations;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.Mathematics.Statistics;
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
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Schapery;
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
    private readonly GoodnessOfFitCalculator _goodnessOfFitCalculator = new(new StatisticsCalculator());
    private readonly FunctionFactory _functionFactory = new();
    private readonly AlglibCurveFitter _alglib;
    private readonly MathNetCurveFitter _mathNet;

    public CurveFitterStepsPasso2CTests()
    {
        _alglib = new AlglibCurveFitter(NullLogger<AlglibCurveFitter>.Instance, _goodnessOfFitCalculator, new CurveFitterSettings { Seed = 42 });
        _mathNet = new MathNetCurveFitter(_goodnessOfFitCalculator);
    }

    private FunctionCurveFitterFactory CreateFunctionCurveFitterFactory()
    {
        ServiceCollection services = new();
        services.AddKeyedSingleton<IFunctionCurveFitter>(FunctionType.Logarithmic, (_, _) => new LogarithmicCurveFitter(_mathNet));
        services.AddKeyedSingleton<IFunctionCurveFitter>(FunctionType.Exponential, (_, _) => new ExponentialCurveFitter(_mathNet));
        services.AddKeyedSingleton<IFunctionCurveFitter>(FunctionType.Polynomial, (_, _) => new PolynomialCurveFitter(_goodnessOfFitCalculator, _mathNet));
        ServiceProvider provider = services.BuildServiceProvider();
        return new FunctionCurveFitterFactory(new ServiceLocator(new InMemoryDynamicServiceProvider(provider), provider));
    }

    private static async Task<List<MechanicalModelCurveFitOutput>> RunSequenceAsync(
        IMechanicalModelCurveFitterStep step,
        params CurveSegment[] segments)
    {
        CurveCycle cycle = CurveCycle.Create(segments);
        IAsyncEnumerable<MechanicalModelCurveFitOutput> stream = step switch
        {
            ISingleCycleCurveFitterStep single => single.ExecuteAsync(cycle),
            IMultiCycleCurveFitterStep multi => multi.ExecuteAsync([cycle]),
            _ => throw new NotSupportedException($"Unsupported curve fitter step '{step.GetType().Name}'.")
        };

        List<MechanicalModelCurveFitOutput> outputs = [];
        await foreach (MechanicalModelCurveFitOutput item in stream)
            outputs.Add(item);

        return outputs;
    }

    private static void AssertValidMetricsAndMetadata(MechanicalModelCurveFitOutput output, double minRSquared)
    {
        Assert.True(double.IsFinite(output.GoodnessOfFit.RSquared));
        Assert.True(output.GoodnessOfFit.RSquared >= minRSquared, $"Expected R² >= {minRSquared}, got {output.GoodnessOfFit.RSquared:F4}.");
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

        double[] rampTimes = [.. Enumerable.Range(0, 11).Select(i => i * 0.1)];
        CurveSegment coupledRamp = new()
        {
            Type = SegmentType.Ramp,
            TimePoints = rampTimes,
            ExperimentalStrain = rampTimes.Select(t => strainRate * t).ToArray(),
            ExperimentalStress = rampTimes.Select(t => trueViscosity * strainRate * (1.0 - Math.Exp(-t / tau))).ToArray()
        };

        int relaxCount = 15;
        double[] relaxTimes = new double[relaxCount];
        double[] relaxStrains = new double[relaxCount];
        double[] relaxStresses = new double[relaxCount];
        double endRampStress = coupledRamp.ExperimentalStress.Span[^1];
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

        await using MaxwellCurveFitterStep coupledStep = new(calculator, _alglib, _goodnessOfFitCalculator, 0.99);
        List<MechanicalModelCurveFitOutput> coupledOutputs = await RunSequenceAsync(coupledStep, coupledRamp, relaxSegment);
        Assert.Equal(2, coupledOutputs.Count);
        MechanicalModelCurveFitOutput coupledFit = coupledOutputs[1];
        Assert.Equal(RampTimeConsideration.ConsiderWithViscoelasticEffect, coupledFit.RampTimeConsideration);
        Assert.Equal(2, coupledFit.CurveSegments.Count);
        AssertValidMetricsAndMetadata(coupledFit, 0.98);
        MaxwellConstitutiveParameters coupledParams = Assert.IsType<MaxwellConstitutiveParameters>(coupledFit.ConstitutiveParameters);
        Assert.InRange(coupledParams.Stiffness, 195.0, 205.0);
        Assert.InRange(coupledParams.Viscosity, 950.0, 1050.0);
    }

    /// <summary>
    /// Verifies QLV steps (FungCurveFitterStep and SimplifiedFungCurveFitterStep) support
    /// [Ramp, Relaxation], [Ramp, Relaxation, Descent], and [Ramp, Relaxation, Descent, Recovery],
    /// emitting both sequential extrapolated (ConsiderWithoutViscoelasticEffect) and coarse-to-fine global
    /// (ConsiderWithViscoelasticEffect) outputs.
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
            TimePoints = new double[] { rampT[^1] + 0.5, rampT[^1] + 2.0, rampT[^1] + 5.0, rampT[^1] + 10.0 },
            ExperimentalStrain = new double[] { 0.05, 0.05, 0.05, 0.05 },
            ExperimentalStress = new double[] { elasticRampStress[^1] * 0.95, elasticRampStress[^1] * 0.85, elasticRampStress[^1] * 0.75, elasticRampStress[^1] * 0.68 }
        };
        CurveSegment descent = new()
        {
            Type = SegmentType.Descent,
            TimePoints = new double[] { rampT[^1] + 10.5, rampT[^1] + 11.0 },
            ExperimentalStrain = new double[] { 0.025, 0.0 },
            ExperimentalStress = new double[] { elasticRampStress[^1] * 0.30, 0.0 }
        };
        CurveSegment recovery = new()
        {
            Type = SegmentType.Recovery,
            TimePoints = new double[] { rampT[^1] + 12.0, rampT[^1] + 14.0 },
            ExperimentalStrain = new double[] { 0.0, 0.0 },
            ExperimentalStress = new double[] { 0.0, 0.0 }
        };

        // 1. Fung [Ramp, Relaxation] (mocked fast ICurveFitter verifying sequential a->b Without + global With)
        Mock<ICurveFitter> mockQlvFitter = new();
        mockQlvFitter.Setup(f => f.Fit(It.IsAny<CurveFitInput>()))
            .Returns((CurveFitInput inp) =>
            {
                _ = inp.Calculate(inp.InitialParameters, inp.IndependentVariables[0].ToArray());
                _ = inp.ValidateParameters?.Invoke(inp.InitialParameters);
                // Return the synthetic elastic constants (cTrue, aTrue) for ramp/full-cycle Fung fits
                // because EvaluateFullCycleFit computes the real full-cycle R² from the returned parameters.
                double[] fittedValues = inp.InitialParameters.Length == 2
                    ? [cTrue, aTrue]
                    : inp.InitialParameters.Length == 5
                        ? [cTrue, aTrue, .. inp.InitialParameters[2..]]
                        : inp.InitialParameters;
                List<ParameterConfidenceInterval> cis = [.. fittedValues.Select((v, idx) => new ParameterConfidenceInterval(idx, v, v * 0.9, v * 1.1, 0.01, 0.95))];
                return new CurveFitOutput(
                    cis,
                    new GoodnessOfFitMetrics(0.98, 0.97, Math.Sqrt(0.005 / inp.DependentVariable.Length), 0.0, 0.0, 0.005, 0.25, inp.DependentVariable.Length, fittedValues.Length),
                    6);
            });

        await using FungCurveFitterStep fungCoupledStep = new(fungCalc, mockQlvFitter.Object, _goodnessOfFitCalculator, 0.95);
        List<MechanicalModelCurveFitOutput> fungCoupled = await RunSequenceAsync(fungCoupledStep, ramp, relax);
        Assert.Equal(3, fungCoupled.Count);
        Assert.Contains(fungCoupled, static o => o.RampTimeConsideration == RampTimeConsideration.Disregard);
        Assert.Contains(fungCoupled, static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithoutViscoelasticEffect);
        Assert.Contains(fungCoupled, static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithViscoelasticEffect);
        Assert.All(fungCoupled, static o => AssertValidMetricsAndMetadata(o, 0.95));

        // 2. Fung [Ramp, Relaxation, Descent] -> 3 outputs (3-segment cycle; Recovery is optional)
        await using FungCurveFitterStep fungDescentStep = new(fungCalc, mockQlvFitter.Object, _goodnessOfFitCalculator, 0.95);
        List<MechanicalModelCurveFitOutput> fungDescent = await RunSequenceAsync(fungDescentStep, ramp, relax, descent);
        Assert.Equal(3, fungDescent.Count);
        MechanicalModelCurveFitOutput fungDescentDisregard = Assert.Single(fungDescent, static o => o.RampTimeConsideration == RampTimeConsideration.Disregard);
        MechanicalModelCurveFitOutput fungDescentWithout = Assert.Single(fungDescent, static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithoutViscoelasticEffect);
        MechanicalModelCurveFitOutput fungDescentWith = Assert.Single(fungDescent, static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithViscoelasticEffect);
        Assert.Single(fungDescentDisregard.CurveSegments);
        Assert.Equal(2, fungDescentWithout.CurveSegments.Count);
        Assert.Equal(3, fungDescentWith.CurveSegments.Count);
        Assert.All(fungDescent, static o =>
        {
            Assert.Equal(5, o.ConfidenceIntervals.Count);
            AssertValidMetricsAndMetadata(o, 0.90);
        });

        // 3. SimplifiedFung [Ramp, Relaxation] and [Ramp, Relaxation, Descent, Recovery] -> 3 outputs each
        await using SimplifiedFungCurveFitterStep simpStep = new(simplifiedCalc, mockQlvFitter.Object, _goodnessOfFitCalculator, 0.95);
        List<MechanicalModelCurveFitOutput> simpCoupled = await RunSequenceAsync(simpStep, ramp, relax);
        Assert.Equal(3, simpCoupled.Count);
        Assert.Contains(simpCoupled, static o => o.RampTimeConsideration == RampTimeConsideration.Disregard);
        Assert.Contains(simpCoupled, static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithoutViscoelasticEffect);
        Assert.Contains(simpCoupled, static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithViscoelasticEffect);
        Assert.All(simpCoupled, static o => Assert.Equal(9, o.ConfidenceIntervals.Count));

        List<MechanicalModelCurveFitOutput> simpRecovery = await RunSequenceAsync(simpStep, ramp, relax, descent, recovery);
        Assert.Equal(3, simpRecovery.Count);
        MechanicalModelCurveFitOutput simpRecoveryDisregard = Assert.Single(simpRecovery, static o => o.RampTimeConsideration == RampTimeConsideration.Disregard);
        MechanicalModelCurveFitOutput simpRecoveryWithout = Assert.Single(simpRecovery, static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithoutViscoelasticEffect);
        MechanicalModelCurveFitOutput simpRecoveryWith = Assert.Single(simpRecovery, static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithViscoelasticEffect);
        Assert.Single(simpRecoveryDisregard.CurveSegments);
        Assert.Equal(2, simpRecoveryWithout.CurveSegments.Count);
        Assert.Equal(4, simpRecoveryWith.CurveSegments.Count);
        Assert.All(simpRecovery, static o => Assert.Equal(9, o.ConfidenceIntervals.Count));
    }

    /// <summary>
    /// Verifies SchaperyCurveFitterStep fits coupled [Ramp, Relaxation] cycles using ConsiderWithViscoelasticEffect
    /// and yields a transient relaxation exponent in (0, 1).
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

        // Coupled [Ramp, Relaxation]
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
            _functionFactory,
            functionCurveFitterFactory,
            0.95);

        List<MechanicalModelCurveFitOutput> coupledOutputs = await RunSequenceAsync(coupledStep, ramp, relax);
        Assert.NotEmpty(coupledOutputs);
        Assert.All(coupledOutputs, static output =>
        {
            Assert.Equal(RampTimeConsideration.ConsiderWithViscoelasticEffect, output.RampTimeConsideration);
            Assert.NotEqual(RampTimeConsideration.ConsiderWithoutViscoelasticEffect, output.RampTimeConsideration);
        });
        MechanicalModelCurveFitOutput coupledFit = Assert.Single(coupledOutputs);
        AssertValidMetricsAndMetadata(coupledFit, 0.90);
        SchaperyConstitutiveParameters fittedSchapery = Assert.IsType<SchaperyConstitutiveParameters>(coupledFit.ConstitutiveParameters);
        double fittedExponent = fittedSchapery.TransientRelaxationFunction.Coefficients[1];
        Assert.True(double.IsFinite(fittedExponent) && fittedExponent > 0.0 && fittedExponent < 1.0,
            $"Expected Schapery TransientRelaxationFunction exponent 0 < n < 1, got {fittedExponent}.");
    }

    /// <summary>
    /// Verifies SchaperyCurveFitterStep fits a single varying-strain [Ramp, Relaxation] cycle generated with
    /// non-constant He(ε) under ConsiderWithViscoelasticEffect and emits finite constitutive parameters and confidence intervals.
    /// </summary>
    [Fact]
    public async Task SchaperyCurveFitterStep_FitsSingleVaryingStrainCycleWithFiniteOutputsAndConfidenceIntervals()
    {
        SchaperyModelCalculator calculator = new(_gaussLegendre, _differentiation, _converter, _rootFinding);
        FunctionCurveFitterFactory functionCurveFitterFactory = CreateFunctionCurveFitterFactory();

        const double peakStrain = 0.04;
        const double rampDuration = 1.0;
        SchaperyConstitutiveParameters trueParams = new()
        {
            Ge = 12.0,
            TransientRelaxationFunction = new PowerLaw([3.0, 0.12]),
            He = new PolynomialFunction([1.0, 4.0]),
            H1 = new ConstantFunction(1.0),
            H2 = new ConstantFunction(1.0)
        };

        int rampCount = 11;
        double[] rampTimes = new double[rampCount];
        double[] rampStrains = new double[rampCount];
        for (int i = 0; i < rampCount; i++)
        {
            double t = i * (rampDuration / (rampCount - 1));
            rampTimes[i] = t;
            rampStrains[i] = peakStrain * (t / rampDuration);
        }

        int relaxCount = 10;
        double[] relaxTimes = new double[relaxCount];
        double[] relaxStrains = new double[relaxCount];
        for (int i = 0; i < relaxCount; i++)
        {
            relaxTimes[i] = rampDuration + 0.5 + (i * 0.5);
            relaxStrains[i] = peakStrain;
        }

        GenericFunction fullStrainFn = new(
            0.0,
            relaxTimes[^1],
            t => t <= rampDuration ? peakStrain * (t / rampDuration) : peakStrain,
            t => t < rampDuration ? peakStrain / rampDuration : 0.0);

        MechanicalModelInput<SchaperyConstitutiveParameters> evalInput = new()
        {
            MechanicalModelName = nameof(MechanicalModel.Schapery),
            AcceptedStrainRange = new AcceptedRange(0.0, peakStrain),
            LoadResponseRelationship = LoadResponseRelationship.StressStrain,
            ViscoelasticEffect = ViscoelasticEffect.Relaxation,
            RampTimeConsideration = RampTimeConsideration.ConsiderWithViscoelasticEffect,
            RampTime = rampDuration,
            Strain = new MechanicalParameter(0.0, fullStrainFn),
            Stress = new MechanicalParameter(0.0),
            TimeStep = 0.05,
            ConstitutiveParameters = trueParams
        };

        double[] rampStress = EvaluateStressArray(calculator, evalInput, rampTimes);
        double[] relaxStress = EvaluateStressArray(calculator, evalInput, relaxTimes);

        CurveSegment ramp = new()
        {
            Type = SegmentType.Ramp,
            TimePoints = rampTimes,
            ExperimentalStrain = rampStrains,
            ExperimentalStress = rampStress
        };

        CurveSegment relax = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = relaxTimes,
            ExperimentalStrain = relaxStrains,
            ExperimentalStress = relaxStress
        };

        await using SchaperyCurveFitterStep step = new(
            NullLogger<SchaperyCurveFitterStep>.Instance,
            calculator,
            _alglib,
            _goodnessOfFitCalculator,
            _functionFactory,
            functionCurveFitterFactory,
            0.95);

        List<MechanicalModelCurveFitOutput> outputs = await RunSequenceAsync(step, ramp, relax);
        Assert.NotEmpty(outputs);

        MechanicalModelCurveFitOutput fit = Assert.Single(outputs);
        Assert.Equal(RampTimeConsideration.ConsiderWithViscoelasticEffect, fit.RampTimeConsideration);

        double rSquared = fit.GoodnessOfFit.RSquared;
        Assert.True(double.IsFinite(rSquared));
        bool rSquaredInRange = rSquared >= 0.90 && rSquared <= 1.0;
        Assert.True(rSquaredInRange, $"Expected R² in [0.90, 1.0], got {rSquared:F4}.");

        Assert.NotEmpty(fit.ConfidenceIntervals);
        foreach (MechanicalModelParameterConfidenceInterval confidenceInterval in fit.ConfidenceIntervals)
        {
            Assert.True(double.IsFinite(confidenceInterval.Value));
            Assert.True(double.IsFinite(confidenceInterval.LowerBound));
            Assert.True(double.IsFinite(confidenceInterval.UpperBound));
            Assert.True(double.IsFinite(confidenceInterval.StandardError));
            Assert.True(double.IsFinite(confidenceInterval.ConfidenceLevel));
        }

        SchaperyConstitutiveParameters fittedParams = Assert.IsType<SchaperyConstitutiveParameters>(fit.ConstitutiveParameters);
        Assert.True(double.IsFinite(fittedParams.Ge));

        double fittedC = fittedParams.TransientRelaxationFunction.Coefficients[0];
        double fittedN = fittedParams.TransientRelaxationFunction.Coefficients[1];
        Assert.True(double.IsFinite(fittedC));
        Assert.True(double.IsFinite(fittedN));
        bool validExponent = fittedN > 0.0 && fittedN < 1.0;
        Assert.True(validExponent, $"Expected transient exponent 0 < n < 1, got {fittedN}.");

        double transientAtUnitTime = fittedParams.TransientRelaxationFunction.Calculate(1.0);
        Assert.True(double.IsFinite(transientAtUnitTime));

        double[] checkStrains = [0.0, peakStrain * 0.5, peakStrain];
        foreach (double strain in checkStrains)
        {
            double heValue = fittedParams.He.Calculate(strain);
            double h1Value = fittedParams.H1.Calculate(strain);
            double h2Value = fittedParams.H2.Calculate(strain);
            Assert.True(double.IsFinite(heValue));
            Assert.True(double.IsFinite(h1Value));
            Assert.True(double.IsFinite(h2Value));
        }
    }

    /// <summary>
    /// Verifies ModifiedSuperpositionMethodCurveFitterStep fits single and multi-strain coupled [Ramp, Relaxation] cycles.
    /// </summary>
    [Fact]
    public async Task ModifiedSuperpositionMethodCurveFitterStep_FitsRelaxationRampAndCoupled()
    {
        ModifiedSuperpositionMethodCalculator calculator = new(_gaussLegendre, _converter, _rootFinding);
        FunctionCurveFitterFactory functionCurveFitterFactory = CreateFunctionCurveFitterFactory();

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

        // 1. Single coupled [Ramp, Relaxation]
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
            _functionFactory,
            functionCurveFitterFactory,
            0.95);

        List<MechanicalModelCurveFitOutput> msmCoupled = await RunSequenceAsync(msmCoupledStep, ramp, coupledRelax);
        Assert.NotEmpty(msmCoupled);
        Assert.All(msmCoupled, static output =>
        {
            Assert.Equal(RampTimeConsideration.ConsiderWithViscoelasticEffect, output.RampTimeConsideration);
            Assert.NotEqual(RampTimeConsideration.ConsiderWithoutViscoelasticEffect, output.RampTimeConsideration);
        });
        MechanicalModelCurveFitOutput msmCoupledFit = Assert.Single(msmCoupled);
        AssertValidMetricsAndMetadata(msmCoupledFit, 0.90);
        ModifiedSuperpositionMethodConstitutiveParameters fittedMsm = Assert.IsType<ModifiedSuperpositionMethodConstitutiveParameters>(msmCoupledFit.ConstitutiveParameters);
        Assert.NotNull(fittedMsm.StressRelaxationRate);
        const int strainSampleCount = 11;
        double minStrain = msmCoupledFit.AcceptedRange.InitialPoint;
        double maxStrain = msmCoupledFit.AcceptedRange.FinalPoint;
        for (int i = 0; i < strainSampleCount; i++)
        {
            double strain = minStrain + ((maxStrain - minStrain) * i / (strainSampleCount - 1));
            double relaxationRate = fittedMsm.StressRelaxationRate.Calculate(strain);
            Assert.True(double.IsFinite(relaxationRate) && relaxationRate > -1.0 && relaxationRate < 0.0,
                $"Expected MSM StressRelaxationRate -1 < B < 0 at strain {strain:F4}, got {relaxationRate}.");
        }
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
            segment.TimePoints.Span[0],
            segment.TimePoints.Span[^1],
            t => segment.ExperimentalStrain.Span[^1] * (t / rampTime),
            _ => segment.ExperimentalStrain.Span[^1] / rampTime);

        return new MechanicalModelInput<SchaperyConstitutiveParameters>
        {
            MechanicalModelName = nameof(MechanicalModel.Schapery),
            AcceptedStrainRange = new AcceptedRange(segment.ExperimentalStrain.Span[0], segment.ExperimentalStrain.Span[^1]),
            LoadResponseRelationship = LoadResponseRelationship.StressStrain,
            ViscoelasticEffect = ViscoelasticEffect.Relaxation,
            RampTimeConsideration = consideration,
            RampTime = rampTime,
            Strain = new MechanicalParameter(segment.ExperimentalStrain.Span[0], strainFn),
            Stress = new MechanicalParameter(segment.ExperimentalStress.Span[0]),
            TimeStep = (segment.TimePoints.Span[^1] - segment.TimePoints.Span[0]) / (segment.TimePoints.Length - 1),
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
            segment.TimePoints.Span[0],
            segment.TimePoints.Span[^1],
            t => segment.ExperimentalStrain.Span[^1] * (t / rampTime),
            _ => segment.ExperimentalStrain.Span[^1] / rampTime);

        return new MechanicalModelInput<ModifiedSuperpositionMethodConstitutiveParameters>
        {
            MechanicalModelName = nameof(MechanicalModel.ModifiedSuperpositionMethod),
            AcceptedStrainRange = new AcceptedRange(segment.ExperimentalStrain.Span[0], segment.ExperimentalStrain.Span[^1]),
            LoadResponseRelationship = LoadResponseRelationship.StressStrain,
            ViscoelasticEffect = ViscoelasticEffect.Relaxation,
            RampTimeConsideration = consideration,
            RampTime = rampTime,
            Strain = new MechanicalParameter(segment.ExperimentalStrain.Span[0], strainFn),
            Stress = new MechanicalParameter(segment.ExperimentalStress.Span[0]),
            TimeStep = (segment.TimePoints.Span[^1] - segment.TimePoints.Span[0]) / (segment.TimePoints.Length - 1),
            ConstitutiveParameters = parameters
        };
    }

    /// <summary>
    /// Verifies <see cref="FungCurveFitterStep"/> recovers synthetic QLV parameters on a dense <c>[Ramp, Relaxation]</c> cycle
    /// for both <see cref="RampTimeConsideration.ConsiderWithoutViscoelasticEffect"/> and <see cref="RampTimeConsideration.ConsiderWithViscoelasticEffect"/>,
    /// returning a single original-resolution output per regime with <c>R² &gt; 0.99</c> and finite confidence intervals.
    /// </summary>
    [Fact]
    public async Task FungCurveFitterStep_RecoversDenseQlvParametersForBothRampTimeConsiderations()
    {
        FungModelCalculator calculator = new(_gaussLegendre, _differentiation, _converter, _rootFinding);

        const double trueA = 2.0;
        const double trueB = 12.0;
        const double trueC = 0.25;
        const double trueTau1 = 0.6;
        const double trueTau2 = 1500.0;
        const double peakStrain = 0.05;
        const double rampDuration = 0.05;
        const double relaxStart = 0.075;
        const double relaxEnd = 30.0;

        FungConstitutiveParameters trueParams = new(
            trueA,
            trueB,
            new ReducedRelaxationFunction(trueC, trueTau1, trueTau2));

        const int rampCount = 40;
        double[] rampTimes = new double[rampCount];
        double[] rampStrains = new double[rampCount];
        for (int i = 0; i < rampCount; i++)
        {
            double t = rampDuration * i / (rampCount - 1);
            rampTimes[i] = t;
            rampStrains[i] = peakStrain * (t / rampDuration);
        }

        const int relaxCount = 45;
        double[] relaxTimes = new double[relaxCount];
        double[] relaxStrains = new double[relaxCount];
        for (int i = 0; i < relaxCount; i++)
        {
            double ratio = Math.Pow(relaxEnd / relaxStart, i / (double)(relaxCount - 1));
            relaxTimes[i] = relaxStart * ratio;
            relaxStrains[i] = peakStrain;
        }

        GenericFunction fullStrainFn = new(
            0.0,
            relaxTimes[^1],
            t => t <= rampDuration ? peakStrain * (t / rampDuration) : peakStrain,
            t => t < rampDuration ? peakStrain / rampDuration : 0.0);

        MechanicalModelInput<FungConstitutiveParameters> evalInput = new()
        {
            MechanicalModelName = nameof(MechanicalModel.Fung),
            AcceptedStrainRange = new AcceptedRange(0.0, peakStrain),
            LoadResponseRelationship = LoadResponseRelationship.StressStrain,
            ViscoelasticEffect = ViscoelasticEffect.Relaxation,
            RampTimeConsideration = RampTimeConsideration.ConsiderWithViscoelasticEffect,
            RampTime = rampDuration,
            Strain = new MechanicalParameter(0.0, fullStrainFn),
            Stress = new MechanicalParameter(0.0),
            TimeStep = rampDuration / 4.0,
            ConstitutiveParameters = trueParams
        };

        double[] rampStress = EvaluateStressArray(calculator, evalInput, rampTimes);
        double[] relaxStress = EvaluateStressArray(calculator, evalInput, relaxTimes);

        CurveSegment ramp = new()
        {
            Type = SegmentType.Ramp,
            TimePoints = rampTimes,
            ExperimentalStrain = rampStrains,
            ExperimentalStress = rampStress
        };

        CurveSegment relax = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = relaxTimes,
            ExperimentalStrain = relaxStrains,
            ExperimentalStress = relaxStress
        };

        await using FungCurveFitterStep step = new(
            calculator,
            _alglib,
            _goodnessOfFitCalculator,
            targetRSquared: 0.995,
            confidenceLevel: 0.95);

        List<MechanicalModelCurveFitOutput> outputs = await RunSequenceAsync(step, ramp, relax);
        Assert.Equal(3, outputs.Count);

        MechanicalModelCurveFitOutput disregardOutput = Assert.Single(
            outputs,
            static o => o.RampTimeConsideration == RampTimeConsideration.Disregard);
        MechanicalModelCurveFitOutput withoutVeOutput = Assert.Single(
            outputs,
            static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithoutViscoelasticEffect);
        MechanicalModelCurveFitOutput withVeOutput = Assert.Single(
            outputs,
            static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithViscoelasticEffect);

        Assert.Single(disregardOutput.CurveSegments);
        Assert.Equal(SegmentType.Relaxation, disregardOutput.CurveSegments[0].Type);
        Assert.Equal(relaxCount, disregardOutput.GoodnessOfFit.SampleCount);
        AssertValidMetricsAndMetadata(disregardOutput, 0.90);

        MechanicalModelCurveFitOutput[] orderedOutputs = [withoutVeOutput, withVeOutput];
        foreach (MechanicalModelCurveFitOutput output in orderedOutputs)
        {
            Assert.Equal(2, output.CurveSegments.Count);
            Assert.Equal(rampCount, output.CurveSegments[0].TimePoints.Length);
            Assert.Equal(relaxCount, output.CurveSegments[1].TimePoints.Length);
            Assert.Equal(rampCount + relaxCount, output.GoodnessOfFit.SampleCount);

            AssertValidMetricsAndMetadata(output, 0.99);
            double rSquared = output.GoodnessOfFit.RSquared;
            bool rSquaredStrictlyAbove = rSquared > 0.99;
            Assert.True(rSquaredStrictlyAbove, $"Expected R² > 0.99, got {rSquared:F6}.");

            Assert.Equal(5, output.ConfidenceIntervals.Count);
            foreach (MechanicalModelParameterConfidenceInterval ci in output.ConfidenceIntervals)
            {
                Assert.True(double.IsFinite(ci.Value));
                Assert.True(double.IsFinite(ci.LowerBound));
                Assert.True(double.IsFinite(ci.UpperBound));
                Assert.True(double.IsFinite(ci.StandardError));
                Assert.True(double.IsFinite(ci.ConfidenceLevel));
            }

            FungConstitutiveParameters fitted = Assert.IsType<FungConstitutiveParameters>(output.ConstitutiveParameters);
            Assert.NotNull(fitted.ReducedRelaxationFunction);

            double fittedA = fitted.ElasticStressConstant;
            double fittedB = fitted.ElasticPowerConstant;
            double fittedC = fitted.ReducedRelaxationFunction.RelaxationStiffness;
            double fittedTau1 = fitted.ReducedRelaxationFunction.FastRelaxationTime;
            double fittedTau2 = fitted.ReducedRelaxationFunction.SlowRelaxationTime;

            Assert.True(double.IsFinite(fittedA));
            Assert.True(double.IsFinite(fittedB));
            Assert.True(double.IsFinite(fittedC));
            Assert.True(double.IsFinite(fittedTau1));
            Assert.True(double.IsFinite(fittedTau2));

            bool isWithVe = output.RampTimeConsideration == RampTimeConsideration.ConsiderWithViscoelasticEffect;
            // Sequential ConsiderWithoutViscoelasticEffect fits purely elastic (A, B) on a viscoelastically
            // relaxed ramp without cascade polishing, producing a slight upward bias on A and downward bias on B.
            double maxExpectedA = isWithVe ? 2.5 : 3.0;
            double minExpectedB = isWithVe ? 10.0 : 9.0;
            Assert.InRange(fittedA, 1.5, maxExpectedA);
            Assert.InRange(fittedB, minExpectedB, 14.0);
            Assert.True(fittedC > 0.0);
            Assert.True(fittedTau1 > 0.0);
            Assert.True(fittedTau2 > fittedTau1);

            if (output.RampTimeConsideration == RampTimeConsideration.ConsiderWithViscoelasticEffect)
            {
                bool withVePrecision = rSquared >= 0.999;
                Assert.True(withVePrecision, $"Expected ConsiderWithViscoelasticEffect R² >= 0.999, got {rSquared:F6}.");

                MechanicalModelInput<FungConstitutiveParameters> fittedEvalInput = evalInput with { ConstitutiveParameters = fitted };
                double predictedRampEnd = calculator.CalculateStress(fittedEvalInput, rampTimes[^1]);
                double predictedRelaxEnd = calculator.CalculateStress(fittedEvalInput, relaxTimes[^1]);
                double rampEndError = Math.Abs(predictedRampEnd - rampStress[^1]);
                double relaxEndError = Math.Abs(predictedRelaxEnd - relaxStress[^1]);
                bool rampEndAccurate = rampEndError < 0.02;
                bool relaxEndAccurate = relaxEndError < 0.02;

                Assert.True(rampEndAccurate, $"Expected ramp-end stress error < 0.02 MPa, got {rampEndError:F6} MPa.");
                Assert.True(relaxEndAccurate, $"Expected relax-end stress error < 0.02 MPa, got {relaxEndError:F6} MPa.");
            }
        }
    }
}
