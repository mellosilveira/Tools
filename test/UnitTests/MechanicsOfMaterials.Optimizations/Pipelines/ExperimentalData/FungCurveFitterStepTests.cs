using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.NumericalMethods.Differentiations;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
using MelloSilveiraTools.Mathematics.Statistics;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.Fung;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.QuasiLinear;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace UnitTests.MechanicsOfMaterials.Optimizations.Pipelines.ExperimentalData;

/// <summary>
/// Black-box unit tests for <see cref="FungCurveFitterStep"/> verifying QLV parameter recovery,
/// warm-start boundary/fallback behavior, and graceful handling of degenerate relaxation segments.
/// </summary>
public sealed class FungCurveFitterStepTests
{
    private const double MinC = 1e-4;
    private const double MaxC = 2.0;
    private const double MinFastRelaxationTime = 1e-4;
    private const double MaxFastRelaxationTime = 1.0;
    private const double MinSlowRelaxationTime = 10.0;
    private const double MaxSlowRelaxationTime = 1e6;

    private readonly GaussLegendreIntegration _gaussLegendre = new();
    private readonly Differentiation _differentiation = new();
    private readonly MechanicalParameterConverter _converter = new();
    private readonly BrentMethod _rootFinding = new(NullLogger<BrentMethod>.Instance);
    private readonly GoodnessOfFitCalculator _goodnessOfFitCalculator = new(new StatisticsCalculator());
    private readonly AlglibCurveFitter _alglib;

    public FungCurveFitterStepTests()
    {
        _alglib = new AlglibCurveFitter(NullLogger<AlglibCurveFitter>.Instance, _goodnessOfFitCalculator, new CurveFitterSettings { Seed = 42 });
    }

    private static async Task<List<MechanicalModelCurveFitOutput>> RunSequenceAsync(
        FungCurveFitterStep step,
        params CurveSegment[] segments)
    {
        List<MechanicalModelCurveFitOutput> outputs = [];
        await foreach (MechanicalModelCurveFitOutput item in step.ExecuteAsync(CurveCycle.Create(segments)))
            outputs.Add(item);

        return outputs;
    }

    private static CurveSegment CreateSyntheticRamp(double elasticA, double elasticB, double peakStrain, double rampDuration, int pointCount)
    {
        double[] times = new double[pointCount];
        double[] strains = new double[pointCount];
        double[] stresses = new double[pointCount];

        for (int i = 0; i < pointCount; i++)
        {
            double t = rampDuration * i / (pointCount - 1);
            double strain = peakStrain * (t / rampDuration);
            double exponent = Math.Exp(elasticB * strain);
            times[i] = t;
            strains[i] = strain;
            stresses[i] = elasticA * (exponent - 1.0);
        }

        return new CurveSegment
        {
            Type = SegmentType.Ramp,
            TimePoints = times,
            ExperimentalStrain = strains,
            ExperimentalStress = stresses
        };
    }

    private static void AssertValidOutput(MechanicalModelCurveFitOutput output)
    {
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

        Assert.True(fittedA > 0.0);
        Assert.True(fittedB > 0.0);
        Assert.InRange(fittedC, MinC, MaxC);
        Assert.InRange(fittedTau1, MinFastRelaxationTime, MaxFastRelaxationTime);
        Assert.InRange(fittedTau2, MinSlowRelaxationTime, MaxSlowRelaxationTime);
        Assert.True(fittedTau1 < fittedTau2, $"Expected tau1 < tau2, got tau1={fittedTau1}, tau2={fittedTau2}.");

        Assert.True(double.IsFinite(output.GoodnessOfFit.RSquared));
        Assert.True(double.IsFinite(output.GoodnessOfFit.AdjustedRSquared));
        Assert.True(double.IsFinite(output.GoodnessOfFit.RootMeanSquaredError));
        Assert.True(double.IsFinite(output.GoodnessOfFit.Aic));
        Assert.True(double.IsFinite(output.GoodnessOfFit.Bic));
    }

    /// <summary>
    /// Verifies <see cref="FungCurveFitterStep"/> recovers positive physical QLV parameters with high <c>R²</c>
    /// for both <see cref="RampTimeConsideration.ConsiderWithoutViscoelasticEffect"/> and
    /// <see cref="RampTimeConsideration.ConsiderWithViscoelasticEffect"/> on synthetic <c>[Ramp, Relaxation]</c> data.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_SyntheticFungCycle_RecoversPhysicalParametersWithHighRSquared()
    {
        // Arrange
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
        const int rampCount = 40;
        const int relaxCount = 45;

        FungConstitutiveParameters trueParams = new(
            trueA,
            trueB,
            new ReducedRelaxationFunction(trueC, trueTau1, trueTau2));

        double[] rampTimes = new double[rampCount];
        double[] rampStrains = new double[rampCount];
        for (int i = 0; i < rampCount; i++)
        {
            double t = rampDuration * i / (rampCount - 1);
            rampTimes[i] = t;
            rampStrains[i] = peakStrain * (t / rampDuration);
        }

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

        double[] rampStress = new double[rampCount];
        for (int i = 0; i < rampCount; i++)
            rampStress[i] = calculator.CalculateStress(evalInput, rampTimes[i]);

        double[] relaxStress = new double[relaxCount];
        for (int i = 0; i < relaxCount; i++)
            relaxStress[i] = calculator.CalculateStress(evalInput, relaxTimes[i]);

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

        // Act
        List<MechanicalModelCurveFitOutput> outputs = await RunSequenceAsync(step, ramp, relax);

        // Assert
        Assert.Equal(3, outputs.Count);
        Assert.Contains(outputs, static o => o.RampTimeConsideration == RampTimeConsideration.Disregard);
        Assert.Contains(outputs, static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithoutViscoelasticEffect);
        Assert.Contains(outputs, static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithViscoelasticEffect);

        foreach (MechanicalModelCurveFitOutput output in outputs)
        {
            AssertValidOutput(output);
            if (output.RampTimeConsideration != RampTimeConsideration.Disregard)
            {
                double rSquared = output.GoodnessOfFit.RSquared;
                bool highRSquared = rSquared > 0.99;
                Assert.True(highRSquared, $"Expected R² > 0.99, got {rSquared:F6}.");
            }
        }
    }

    /// <summary>
    /// Verifies <see cref="FungCurveFitterStep"/> completes gracefully and emits finite bounded parameters
    /// when given flat/non-decaying relaxation stress that triggers default warm-start fallback.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_FlatNonDecayingRelaxation_CompletesGracefullyWithPhysicalBounds()
    {
        // Arrange
        FungModelCalculator calculator = new(_gaussLegendre, _differentiation, _converter, _rootFinding);
        const double peakStrain = 0.05;
        CurveSegment ramp = CreateSyntheticRamp(2.0, 10.0, peakStrain, rampDuration: 1.0, pointCount: 12);
        double heldStress = ramp.ExperimentalStress.Span[^1];

        CurveSegment flatRelaxation = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = new double[] { 1.5, 3.0, 6.0, 12.0, 24.0 },
            ExperimentalStrain = new double[] { peakStrain, peakStrain, peakStrain, peakStrain, peakStrain },
            ExperimentalStress = new double[] { heldStress, heldStress, heldStress, heldStress, heldStress }
        };

        await using FungCurveFitterStep step = new(calculator, _alglib, _goodnessOfFitCalculator, targetRSquared: 0.95);

        // Act
        List<MechanicalModelCurveFitOutput> outputs = await RunSequenceAsync(step, ramp, flatRelaxation);

        // Assert
        Assert.Equal(3, outputs.Count);
        foreach (MechanicalModelCurveFitOutput output in outputs)
            AssertValidOutput(output);
    }

    /// <summary>
    /// Verifies <see cref="FungCurveFitterStep"/> completes gracefully and emits finite bounded parameters
    /// when given a minimal 2-point relaxation segment below the logarithmic regression sample minimum.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_MinimalTwoPointRelaxation_CompletesGracefullyWithPhysicalBounds()
    {
        // Arrange
        FungModelCalculator calculator = new(_gaussLegendre, _differentiation, _converter, _rootFinding);
        const double peakStrain = 0.05;
        CurveSegment ramp = CreateSyntheticRamp(2.0, 10.0, peakStrain, rampDuration: 1.0, pointCount: 12);
        double peakStress = ramp.ExperimentalStress.Span[^1];

        CurveSegment twoPointRelaxation = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = new double[] { 1.5, 10.0 },
            ExperimentalStrain = new double[] { peakStrain, peakStrain },
            ExperimentalStress = new double[] { peakStress * 0.95, peakStress * 0.80 }
        };

        await using FungCurveFitterStep step = new(calculator, _alglib, _goodnessOfFitCalculator, targetRSquared: 0.95);

        // Act
        List<MechanicalModelCurveFitOutput> outputs = await RunSequenceAsync(step, ramp, twoPointRelaxation);

        // Assert
        Assert.Equal(3, outputs.Count);
        foreach (MechanicalModelCurveFitOutput output in outputs)
            AssertValidOutput(output);
    }

    /// <summary>
    /// Verifies via <see cref="ICurveFitter"/> contract observation that <see cref="FungCurveFitterStep"/>
    /// supplies bounded adaptive logarithmic warm-starts on clean Fung decay and falls back to
    /// <c>[0.1, 0.01, 1000.0]</c> on non-decaying or insufficient-point relaxation segments.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_RelaxationWarmStart_RespectsPhysicalBoundsAndFallbackDefaults()
    {
        // Arrange
        FungModelCalculator calculator = new(_gaussLegendre, _differentiation, _converter, _rootFinding);
        const double peakStrain = 0.05;
        CurveSegment ramp = CreateSyntheticRamp(2.0, 10.0, peakStrain, rampDuration: 1.0, pointCount: 12);
        double peakStress = ramp.ExperimentalStress.Span[^1];

        double[] expectedLowerBounds = [MinC, MinFastRelaxationTime, MinSlowRelaxationTime];
        double[] expectedUpperBounds = [MaxC, MaxFastRelaxationTime, MaxSlowRelaxationTime];
        double[] expectedDefaults = [0.1, 0.01, 1000.0];

        List<CurveFitInput> capturedInputs = [];
        Mock<ICurveFitter> mockFitter = new();
        mockFitter.Setup(f => f.Fit(It.IsAny<CurveFitInput>()))
            .Returns((CurveFitInput inp) =>
            {
                capturedInputs.Add(inp);
                List<ParameterConfidenceInterval> cis =
                [
                    .. inp.InitialParameters.Select((v, idx) =>
                        new ParameterConfidenceInterval(idx, v, v * 0.9, v * 1.1, 0.01, 0.95))
                ];
                return new CurveFitOutput(
                    cis,
                    new GoodnessOfFitMetrics(0.98, 0.97, Math.Sqrt(0.005 / inp.DependentVariable.Length), 0.0, 0.0, 0.005, 0.25, inp.DependentVariable.Length, inp.InitialParameters.Length),
                    5);
            });

        // 1. Clean Fung logarithmic decay
        const double trueC = 0.1;
        const double trueTau1 = 0.01;
        const double trueTau2 = 1000.0;
        double logRatio = Math.Log(trueTau2 / trueTau1);
        double slope = trueC / (1.0 + (trueC * logRatio));
        double logTrueTau1 = Math.Log(trueTau1);
        double intercept = 1.0 - (slope * MathematicConstants.EulerMascheroniConstant) + (slope * logTrueTau1);
        double[] cleanTimes = [1.0, 2.0, 3.0, 6.0, 11.0, 21.0, 51.0, 101.0, 201.0, 301.0];
        double[] cleanStrains = [.. Enumerable.Repeat(peakStrain, cleanTimes.Length)];
        double[] cleanStresses = new double[cleanTimes.Length];
        cleanStresses[0] = peakStress;
        for (int i = 1; i < cleanTimes.Length; i++)
        {
            double elapsed = cleanTimes[i] - cleanTimes[0];
            double logElapsed = Math.Log(elapsed);
            cleanStresses[i] = peakStress * (intercept - (slope * logElapsed));
        }

        CurveSegment cleanRelaxation = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = cleanTimes,
            ExperimentalStrain = cleanStrains,
            ExperimentalStress = cleanStresses
        };

        // 2. Non-decaying flat stress
        CurveSegment flatRelaxation = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = new double[] { 1.0, 2.0, 5.0, 10.0, 20.0 },
            ExperimentalStrain = new double[] { peakStrain, peakStrain, peakStrain, peakStrain, peakStrain },
            ExperimentalStress = new double[] { peakStress, peakStress, peakStress, peakStress, peakStress }
        };

        // 3. Insufficient points (< 3)
        CurveSegment twoPointRelaxation = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = new double[] { 1.0, 5.0 },
            ExperimentalStrain = new double[] { peakStrain, peakStrain },
            ExperimentalStress = new double[] { peakStress, peakStress * 0.85 }
        };

        await using FungCurveFitterStep step = new(calculator, mockFitter.Object, _goodnessOfFitCalculator, targetRSquared: 0.95);

        // Act & Assert: Clean Fung decay -> adaptive bounded warm-start for both Disregard and ConsiderWithoutViscoelasticEffect
        _ = await RunSequenceAsync(step, ramp, cleanRelaxation);
        CurveFitInput[] cleanRelaxFits = [.. capturedInputs.Where(static inp => inp.InitialParameters.Length == 3)];
        Assert.Equal(2, cleanRelaxFits.Length);
        foreach (CurveFitInput cleanRelaxFit in cleanRelaxFits)
        {
            Assert.Equal(expectedLowerBounds, cleanRelaxFit.LowerBounds);
            Assert.Equal(expectedUpperBounds, cleanRelaxFit.UpperBounds);
            Assert.InRange(cleanRelaxFit.InitialParameters[0], MinC, MaxC);
            Assert.InRange(cleanRelaxFit.InitialParameters[1], MinFastRelaxationTime, MaxFastRelaxationTime);
            Assert.InRange(cleanRelaxFit.InitialParameters[2], MinSlowRelaxationTime, MaxSlowRelaxationTime);
            Assert.True(cleanRelaxFit.InitialParameters[1] < cleanRelaxFit.InitialParameters[2]);
            Assert.Equal(trueTau1, cleanRelaxFit.InitialParameters[1], 2);
            Assert.True(cleanRelaxFit.InitialParameters[2] >= 1000.0);
        }

        // Act & Assert: Flat non-decaying stress -> exact default fallback [0.1, 0.01, 1000.0]
        capturedInputs.Clear();
        _ = await RunSequenceAsync(step, ramp, flatRelaxation);
        CurveFitInput[] flatRelaxFits = [.. capturedInputs.Where(static inp => inp.InitialParameters.Length == 3)];
        Assert.Equal(2, flatRelaxFits.Length);
        Assert.All(flatRelaxFits, fit => Assert.Equal(expectedDefaults, fit.InitialParameters));

        // Act & Assert: Insufficient points -> exact default fallback [0.1, 0.01, 1000.0]
        capturedInputs.Clear();
        _ = await RunSequenceAsync(step, ramp, twoPointRelaxation);
        CurveFitInput[] twoPointRelaxFits = [.. capturedInputs.Where(static inp => inp.InitialParameters.Length == 3)];
        Assert.Equal(2, twoPointRelaxFits.Length);
        Assert.All(twoPointRelaxFits, fit => Assert.Equal(expectedDefaults, fit.InitialParameters));
    }

    /// <summary>
    /// Verifies that <see cref="FungCurveFitterStep"/> delegates ramp fitting to
    /// <see cref="IFungModelCalculator"/> <c>CalculateElasticResponse</c> with
    /// <see cref="RampTimeConsideration.ConsiderWithoutViscoelasticEffect"/> and <c>ramp.TimePoints</c>,
    /// and delegates relaxation and global fitting to <see cref="IFungModelCalculator"/> <c>CalculateStress</c>.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_RampFitting_DelegatesToCalculatorElasticResponseAndStress()
    {
        // Arrange
        const double elasticOffset = 7.5;
        const double peakStrain = 0.05;
        CurveSegment ramp = CreateSyntheticRamp(2.0, 10.0, peakStrain, rampDuration: 1.0, pointCount: 8);
        double peakStress = ramp.ExperimentalStress.Span[^1];
        CurveSegment relaxation = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = new double[] { 1.5, 3.0, 6.0, 10.0, 15.0, 25.0 },
            ExperimentalStrain = new double[] { peakStrain, peakStrain, peakStrain, peakStrain, peakStrain, peakStrain },
            ExperimentalStress = new double[] { peakStress * 0.95, peakStress * 0.88, peakStress * 0.82, peakStress * 0.77, peakStress * 0.73, peakStress * 0.69 }
        };

        List<(RampTimeConsideration Consideration, double Time, double ElasticA, double ElasticB)> elasticCalls = [];
        List<(RampTimeConsideration Consideration, double Time)> stressCalls = [];

        Mock<IFungModelCalculator> mockCalculator = new();
        mockCalculator
            .Setup(c => c.CalculateElasticResponse(It.IsAny<MechanicalModelInput<FungConstitutiveParameters>>(), It.IsAny<double>()))
            .Returns((MechanicalModelInput<FungConstitutiveParameters> input, double time) =>
            {
                double candidateA = input.ConstitutiveParameters.ElasticStressConstant;
                double candidateB = input.ConstitutiveParameters.ElasticPowerConstant;
                elasticCalls.Add((input.RampTimeConsideration, time, candidateA, candidateB));
                double strain = input.Strain.CalculateValue(time);
                return (candidateA * strain) + (candidateB * 0.1) + elasticOffset;
            });

        mockCalculator
            .Setup(c => c.CalculateStress(It.IsAny<MechanicalModelInput<FungConstitutiveParameters>>(), It.IsAny<double>()))
            .Returns((MechanicalModelInput<FungConstitutiveParameters> input, double time) =>
            {
                stressCalls.Add((input.RampTimeConsideration, time));
                return 1.0 + (0.05 * time);
            });

        List<CurveFitInput> capturedFitInputs = [];
        Mock<ICurveFitter> mockFitter = new();
        mockFitter
            .Setup(f => f.Fit(It.IsAny<CurveFitInput>()))
            .Returns((CurveFitInput inp) =>
            {
                capturedFitInputs.Add(inp);
                double[] timeGrid = inp.IndependentVariables[0].ToArray();
                for (int i = 0; i < timeGrid.Length; i++)
                    _ = inp.Calculate(inp.InitialParameters, [timeGrid[i]]);

                List<ParameterConfidenceInterval> cis =
                [
                    .. inp.InitialParameters.Select((v, idx) =>
                        new ParameterConfidenceInterval(idx, v, v * 0.9, v * 1.1, 0.01, 0.95))
                ];
                return new CurveFitOutput(
                    cis,
                    new GoodnessOfFitMetrics(0.98, 0.97, Math.Sqrt(0.005 / inp.DependentVariable.Length), 0.0, 0.0, 0.005, 0.25, inp.DependentVariable.Length, inp.InitialParameters.Length),
                    4);
            });

        await using FungCurveFitterStep step = new(mockCalculator.Object, mockFitter.Object, _goodnessOfFitCalculator, targetRSquared: 0.95);

        // Act
        List<MechanicalModelCurveFitOutput> outputs = await RunSequenceAsync(step, ramp, relaxation);

        // Assert
        Assert.Equal(3, outputs.Count);
        Assert.NotEmpty(elasticCalls);
        Assert.All(elasticCalls, static call =>
        {
            Assert.Equal(RampTimeConsideration.ConsiderWithoutViscoelasticEffect, call.Consideration);
            Assert.True(call.ElasticA > 0.0);
            Assert.True(call.ElasticB >= 0.0);
        });

        foreach (double expectedRampTime in ramp.TimePoints.ToArray())
        {
            Assert.Contains(elasticCalls, call =>
            {
                double delta = Math.Abs(call.Time - expectedRampTime);
                return delta < 1e-12;
            });
        }

        CurveFitInput rampFitInput = capturedFitInputs[0];
        Assert.Equal(2, rampFitInput.InitialParameters.Length);
        Assert.Equal(ramp.TimePoints.ToArray(), rampFitInput.IndependentVariables[0].ToArray());
        double[] candidateParameters = [3.5, 4.0];
        double evaluatedModifiedElastic = rampFitInput.Calculate(candidateParameters, [ramp.TimePoints.Span[0]]);
        double expectedModifiedElastic = (candidateParameters[0] * ramp.ExperimentalStrain.Span[0]) + (candidateParameters[1] * 0.1) + elasticOffset;
        Assert.Equal(expectedModifiedElastic, evaluatedModifiedElastic, 10);

        Assert.Contains(stressCalls, static call => call.Consideration == RampTimeConsideration.Disregard);
        Assert.Contains(stressCalls, static call => call.Consideration == RampTimeConsideration.ConsiderWithoutViscoelasticEffect);
        Assert.Contains(stressCalls, static call => call.Consideration == RampTimeConsideration.ConsiderWithViscoelasticEffect);
    }

    private static CurveSegment[] CreateSyntheticFourSegmentFungCycle(
        FungModelCalculator calculator,
        FungConstitutiveParameters parameters)
    {
        const double peakStrain = 0.05;
        const double rampEnd = 1.0;
        const double descentStart = 6.5;
        const double descentDuration = 1.0;
        const double descentEnd = descentStart + descentDuration;
        const double recoveryEnd = 12.0;

        double[] rampTimes = [0.0, 0.15, 0.30, 0.45, 0.60, 0.75, 0.90, 1.0];
        double[] relaxTimes = [1.5, 2.0, 2.5, 3.0, 3.8, 4.5, 5.2, 6.0];
        double[] descentTimes = [6.5, 6.7, 6.9, 7.1, 7.3, 7.5];
        double[] recoveryTimes = [8.0, 8.8, 9.6, 10.4, 11.2, 12.0];

        static double EvaluateStrain(double t)
        {
            if (t <= rampEnd)
                return peakStrain * (t / rampEnd);
            if (t <= descentStart)
                return peakStrain;
            if (t <= descentEnd)
                return peakStrain * (1.0 - ((t - descentStart) / descentDuration));

            return 0.0;
        }

        static double EvaluateStrainRate(double t)
        {
            if (t < rampEnd)
                return peakStrain / rampEnd;
            if (t > descentStart && t < descentEnd)
                return -peakStrain / descentDuration;

            return 0.0;
        }

        GenericFunction fullStrainFn = new(0.0, recoveryEnd, EvaluateStrain, EvaluateStrainRate);
        MechanicalModelInput<FungConstitutiveParameters> evalInput = new()
        {
            MechanicalModelName = nameof(MechanicalModel.Fung),
            AcceptedStrainRange = new AcceptedRange(0.0, peakStrain),
            LoadResponseRelationship = LoadResponseRelationship.StressStrain,
            ViscoelasticEffect = ViscoelasticEffect.Relaxation,
            RampTimeConsideration = RampTimeConsideration.ConsiderWithoutViscoelasticEffect,
            RampTime = rampEnd,
            Strain = new MechanicalParameter(0.0, fullStrainFn),
            Stress = new MechanicalParameter(0.0),
            TimeStep = 0.1,
            ConstitutiveParameters = parameters
        };

        CurveSegment BuildSegment(SegmentType type, double[] times)
        {
            double[] strains = new double[times.Length];
            double[] stresses = new double[times.Length];
            for (int i = 0; i < times.Length; i++)
            {
                double t = times[i];
                strains[i] = EvaluateStrain(t);
                stresses[i] = calculator.CalculateStress(evalInput, t);
            }

            return new CurveSegment
            {
                Type = type,
                TimePoints = times,
                ExperimentalStrain = strains,
                ExperimentalStress = stresses
            };
        }

        return
        [
            BuildSegment(SegmentType.Ramp, rampTimes),
            BuildSegment(SegmentType.Relaxation, relaxTimes),
            BuildSegment(SegmentType.Descent, descentTimes),
            BuildSegment(SegmentType.Recovery, recoveryTimes)
        ];
    }

    private static CurveFitOutput CreateMockFitOutput(double[] values, double rSquared, int iterations)
    {
        List<ParameterConfidenceInterval> confidenceIntervals =
        [
            .. values.Select((v, idx) =>
                new ParameterConfidenceInterval(idx, v, v * 0.9, v * 1.1, 0.01, 0.95))
        ];
        double totalSumOfSquares = rSquared < 1.0 ? 0.005 / (1.0 - rSquared) : 1.0;
        return new CurveFitOutput(confidenceIntervals, new GoodnessOfFitMetrics(rSquared, rSquared, 0.0, 0.0, 0.0, 0.005, totalSumOfSquares, Math.Max(values.Length + 1, 10), values.Length), iterations);
    }

    /// <summary>
    /// Verifies that when sequential extrapolation on a 4-segment cycle already meets <c>TargetRSquared</c>,
    /// <see cref="FungCurveFitterStep"/> skips the cascade fallback and executes only stages (a) and (b).
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_FourSegmentCycleMeetingTargetRSquared_SkipsCascadeAndUsesBaselineIterationsOnly()
    {
        // Arrange
        FungModelCalculator calculator = new(_gaussLegendre, _differentiation, _converter, _rootFinding);
        const double trueA = 2.0;
        const double trueB = 10.0;
        const double trueC = 0.2;
        const double trueTau1 = 0.1;
        const double trueTau2 = 500.0;

        FungConstitutiveParameters trueParams = new(trueA, trueB, new ReducedRelaxationFunction(trueC, trueTau1, trueTau2));
        CurveSegment[] cycle = CreateSyntheticFourSegmentFungCycle(calculator, trueParams);

        List<(int ParamCount, int SampleCount)> recordedFitCalls = [];
        Mock<ICurveFitter> mockFitter = new();
        mockFitter
            .Setup(f => f.Fit(It.IsAny<CurveFitInput>()))
            .Returns((CurveFitInput inp) =>
            {
                int paramCount = inp.InitialParameters.Length;
                int sampleCount = inp.IndependentVariables[0].Length;
                recordedFitCalls.Add((paramCount, sampleCount));

                double[] values = paramCount switch
                {
                    2 => [trueA, trueB],
                    3 => [trueC, trueTau1, trueTau2],
                    _ => [trueA, trueB, trueC, trueTau1, trueTau2]
                };

                return CreateMockFitOutput(values, rSquared: 0.999, iterations: 7);
            });

        await using FungCurveFitterStep step = new(calculator, mockFitter.Object, _goodnessOfFitCalculator, targetRSquared: 0.99);

        // Act
        List<MechanicalModelCurveFitOutput> outputs = await RunSequenceAsync(step, cycle);

        // Assert
        Assert.Equal(3, outputs.Count);
        MechanicalModelCurveFitOutput withoutVeOutput = Assert.Single(
            outputs,
            static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithoutViscoelasticEffect);

        double rSquared = withoutVeOutput.GoodnessOfFit.RSquared;
        bool meetsTarget = rSquared >= 0.99;
        Assert.True(meetsTarget, $"Expected R² >= 0.99, got {rSquared:F6}.");
        Assert.Equal(14, withoutVeOutput.Iterations);

        List<(int ParamCount, int SampleCount)> sequentialCalls = [.. recordedFitCalls.TakeWhile(static c => c.ParamCount != 5)];
        Assert.Equal(3, sequentialCalls.Count);
        Assert.Equal((2, cycle[0].TimePoints.Length), sequentialCalls[0]);
        Assert.Equal((3, cycle[1].TimePoints.Length), sequentialCalls[1]);
        Assert.Equal((3, cycle[1].TimePoints.Length), sequentialCalls[2]);
    }
}
