using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.NumericalMethods.Differentiations;
using MelloSilveiraTools.Mathematics.NumericalMethods.Integrals;
using MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms;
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
    private readonly GoodnessOfFitCalculator _goodnessOfFitCalculator = new();
    private readonly AlglibCurveFitter _alglib = new(NullLogger<AlglibCurveFitter>.Instance, new CurveFitterSettings { Seed = 42 });

    private static async Task<List<MechanicalModelCurveFitOutput>> RunSequenceAsync(
        FungCurveFitterStep step,
        params CurveSegment[] segments)
    {
        List<MechanicalModelCurveFitOutput> outputs = [];
        await foreach (MechanicalModelCurveFitOutput item in step.ExecuteAsync(segments))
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

        Assert.True(double.IsFinite(output.RSquared));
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
        Assert.Equal(2, outputs.Count);
        Assert.Contains(outputs, static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithoutViscoelasticEffect);
        Assert.Contains(outputs, static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithViscoelasticEffect);

        foreach (MechanicalModelCurveFitOutput output in outputs)
        {
            AssertValidOutput(output);
            double rSquared = output.RSquared;
            bool highRSquared = rSquared > 0.99;
            Assert.True(highRSquared, $"Expected R² > 0.99, got {rSquared:F6}.");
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
        double heldStress = ramp.ExperimentalStress[^1];

        CurveSegment flatRelaxation = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = [1.5, 3.0, 6.0, 12.0, 24.0],
            ExperimentalStrain = [peakStrain, peakStrain, peakStrain, peakStrain, peakStrain],
            ExperimentalStress = [heldStress, heldStress, heldStress, heldStress, heldStress]
        };

        await using FungCurveFitterStep step = new(calculator, _alglib, _goodnessOfFitCalculator, targetRSquared: 0.95);

        // Act
        List<MechanicalModelCurveFitOutput> outputs = await RunSequenceAsync(step, ramp, flatRelaxation);

        // Assert
        Assert.Equal(2, outputs.Count);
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
        double peakStress = ramp.ExperimentalStress[^1];

        CurveSegment twoPointRelaxation = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = [1.5, 10.0],
            ExperimentalStrain = [peakStrain, peakStrain],
            ExperimentalStress = [peakStress * 0.95, peakStress * 0.80]
        };

        await using FungCurveFitterStep step = new(calculator, _alglib, _goodnessOfFitCalculator, targetRSquared: 0.95);

        // Act
        List<MechanicalModelCurveFitOutput> outputs = await RunSequenceAsync(step, ramp, twoPointRelaxation);

        // Assert
        Assert.Equal(2, outputs.Count);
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
        double peakStress = ramp.ExperimentalStress[^1];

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
                return new CurveFitOutput(cis, 0.005, 0.98, 5);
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
            TimePoints = [1.0, 2.0, 5.0, 10.0, 20.0],
            ExperimentalStrain = [peakStrain, peakStrain, peakStrain, peakStrain, peakStrain],
            ExperimentalStress = [peakStress, peakStress, peakStress, peakStress, peakStress]
        };

        // 3. Insufficient points (< 3)
        CurveSegment twoPointRelaxation = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = [1.0, 5.0],
            ExperimentalStrain = [peakStrain, peakStrain],
            ExperimentalStress = [peakStress, peakStress * 0.85]
        };

        await using FungCurveFitterStep step = new(calculator, mockFitter.Object, _goodnessOfFitCalculator, targetRSquared: 0.95);

        // Act & Assert: Clean Fung decay -> adaptive bounded warm-start
        _ = await RunSequenceAsync(step, ramp, cleanRelaxation);
        CurveFitInput cleanRelaxFit = Assert.Single(capturedInputs, static inp => inp.InitialParameters.Length == 3);
        Assert.Equal(expectedLowerBounds, cleanRelaxFit.LowerBounds);
        Assert.Equal(expectedUpperBounds, cleanRelaxFit.UpperBounds);
        Assert.InRange(cleanRelaxFit.InitialParameters[0], MinC, MaxC);
        Assert.InRange(cleanRelaxFit.InitialParameters[1], MinFastRelaxationTime, MaxFastRelaxationTime);
        Assert.InRange(cleanRelaxFit.InitialParameters[2], MinSlowRelaxationTime, MaxSlowRelaxationTime);
        Assert.True(cleanRelaxFit.InitialParameters[1] < cleanRelaxFit.InitialParameters[2]);
        Assert.Equal(trueTau1, cleanRelaxFit.InitialParameters[1], 2);
        Assert.True(cleanRelaxFit.InitialParameters[2] >= 1000.0);

        // Act & Assert: Flat non-decaying stress -> exact default fallback [0.1, 0.01, 1000.0]
        capturedInputs.Clear();
        _ = await RunSequenceAsync(step, ramp, flatRelaxation);
        CurveFitInput flatRelaxFit = Assert.Single(capturedInputs, static inp => inp.InitialParameters.Length == 3);
        Assert.Equal(expectedDefaults, flatRelaxFit.InitialParameters);

        // Act & Assert: Insufficient points -> exact default fallback [0.1, 0.01, 1000.0]
        capturedInputs.Clear();
        _ = await RunSequenceAsync(step, ramp, twoPointRelaxation);
        CurveFitInput twoPointRelaxFit = Assert.Single(capturedInputs, static inp => inp.InitialParameters.Length == 3);
        Assert.Equal(expectedDefaults, twoPointRelaxFit.InitialParameters);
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
        double peakStress = ramp.ExperimentalStress[^1];
        CurveSegment relaxation = new()
        {
            Type = SegmentType.Relaxation,
            TimePoints = [1.5, 3.0, 6.0, 10.0, 15.0, 25.0],
            ExperimentalStrain = [peakStrain, peakStrain, peakStrain, peakStrain, peakStrain, peakStrain],
            ExperimentalStress = [peakStress * 0.95, peakStress * 0.88, peakStress * 0.82, peakStress * 0.77, peakStress * 0.73, peakStress * 0.69]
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
                double[] timeGrid = inp.IndependentVariables[0];
                for (int i = 0; i < timeGrid.Length; i++)
                    _ = inp.Calculate(inp.InitialParameters, [timeGrid[i]]);

                List<ParameterConfidenceInterval> cis =
                [
                    .. inp.InitialParameters.Select((v, idx) =>
                        new ParameterConfidenceInterval(idx, v, v * 0.9, v * 1.1, 0.01, 0.95))
                ];
                return new CurveFitOutput(cis, 0.005, 0.98, 4);
            });

        await using FungCurveFitterStep step = new(mockCalculator.Object, mockFitter.Object, _goodnessOfFitCalculator, targetRSquared: 0.95);

        // Act
        List<MechanicalModelCurveFitOutput> outputs = await RunSequenceAsync(step, ramp, relaxation);

        // Assert
        Assert.Equal(2, outputs.Count);
        Assert.NotEmpty(elasticCalls);
        Assert.All(elasticCalls, static call =>
        {
            Assert.Equal(RampTimeConsideration.ConsiderWithoutViscoelasticEffect, call.Consideration);
            Assert.True(call.ElasticA > 0.0);
            Assert.True(call.ElasticB >= 0.0);
        });

        foreach (double expectedRampTime in ramp.TimePoints)
        {
            Assert.Contains(elasticCalls, call =>
            {
                double delta = Math.Abs(call.Time - expectedRampTime);
                return delta < 1e-12;
            });
        }

        CurveFitInput rampFitInput = capturedFitInputs[0];
        Assert.Equal(2, rampFitInput.InitialParameters.Length);
        Assert.Equal(ramp.TimePoints, rampFitInput.IndependentVariables[0]);
        double[] candidateParameters = [3.5, 4.0];
        double evaluatedModifiedElastic = rampFitInput.Calculate(candidateParameters, [ramp.TimePoints[0]]);
        double expectedModifiedElastic = (candidateParameters[0] * ramp.ExperimentalStrain[0]) + (candidateParameters[1] * 0.1) + elasticOffset;
        Assert.Equal(expectedModifiedElastic, evaluatedModifiedElastic, 10);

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
        return new CurveFitOutput(confidenceIntervals, 0.005, rSquared, iterations);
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
        Assert.Equal(2, outputs.Count);
        MechanicalModelCurveFitOutput withoutVeOutput = Assert.Single(
            outputs,
            static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithoutViscoelasticEffect);

        double rSquared = withoutVeOutput.RSquared;
        bool meetsTarget = rSquared >= 0.99;
        Assert.True(meetsTarget, $"Expected R² >= 0.99, got {rSquared:F6}.");
        Assert.Equal(14, withoutVeOutput.Iterations);

        List<(int ParamCount, int SampleCount)> sequentialCalls = [.. recordedFitCalls.TakeWhile(static c => c.ParamCount != 5)];
        Assert.Equal(2, sequentialCalls.Count);
        Assert.Equal((2, cycle[0].TimePoints.Length), sequentialCalls[0]);
        Assert.Equal((3, cycle[1].TimePoints.Length), sequentialCalls[1]);
    }

    /// <summary>
    /// Verifies that when baseline sequential extrapolation on a 4-segment cycle falls below <c>TargetRSquared</c>,
    /// <see cref="FungCurveFitterStep"/> executes the full Coordinated Cascade in order
    /// (post-ramp <c>G</c>, full-cycle <c>(A,B)</c>, <c>G</c> re-polish, joint <c>(A,B,G)</c>),
    /// recovers the higher-<c>R²</c> fit, accumulates iterations, and emits properly labeled <c>ConfidenceIntervals</c>.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_FourSegmentCycleBelowTargetRSquared_RunsCoordinatedCascadeAndRecoversBetterFit()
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
        int rampLength = cycle[0].TimePoints.Length;
        int relaxLength = cycle[1].TimePoints.Length;
        int postRampLength = cycle[1].TimePoints.Length + cycle[2].TimePoints.Length + cycle[3].TimePoints.Length;
        int fullCycleLength = rampLength + postRampLength;

        int sequentialCallIndex = 0;
        List<(int ParamCount, int SampleCount, CurveFitProfile Profile)> sequentialTrace = [];
        Mock<ICurveFitter> mockFitter = new();
        mockFitter
            .Setup(f => f.Fit(It.IsAny<CurveFitInput>()))
            .Returns((CurveFitInput inp) =>
            {
                int paramCount = inp.InitialParameters.Length;
                int sampleCount = inp.IndependentVariables[0].Length;

                // Stop recording sequential trace once global ConsiderWithViscoelasticEffect begins (Automatic 5-param stage).
                if (sequentialCallIndex >= 6)
                    return CreateMockFitOutput([trueA, trueB, trueC, trueTau1, trueTau2], rSquared: 0.999, iterations: 5);

                sequentialTrace.Add((paramCount, sampleCount, inp.Profile));
                sequentialCallIndex++;

                return sequentialCallIndex switch
                {
                    // (a) Baseline ramp (A, B) -> shifted values
                    1 => CreateMockFitOutput([3.5, 14.0], rSquared: 0.995, iterations: 3),
                    // (b) Baseline relaxation G -> shifted values
                    2 => CreateMockFitOutput([0.9, 0.6, 30.0], rSquared: 0.995, iterations: 4),
                    // Level 1a: post-ramp G -> partially improved
                    3 => CreateMockFitOutput([0.8, 0.5, 40.0], rSquared: 0.995, iterations: 5),
                    // Level 1b: full-cycle (A, B) -> improved over shifted [3.5, 14.0] while keeping R² < 0.99
                    4 => CreateMockFitOutput([2.4, 11.2], rSquared: 0.995, iterations: 6),
                    // Level 1c: post-ramp G re-polish -> further improved while keeping R² < 0.99
                    5 => CreateMockFitOutput([0.65, 0.4, 60.0], rSquared: 0.995, iterations: 7),
                    // Level 2: joint (A, B, G) polish -> exact true fit
                    6 => CreateMockFitOutput([trueA, trueB, trueC, trueTau1, trueTau2], rSquared: 0.999, iterations: 8),
                    _ => throw new InvalidOperationException("Unexpected sequential fit call.")
                };
            });

        await using FungCurveFitterStep step = new(calculator, mockFitter.Object, _goodnessOfFitCalculator, targetRSquared: 0.99);

        // Act
        List<MechanicalModelCurveFitOutput> outputs = await RunSequenceAsync(step, cycle);

        // Assert
        Assert.Equal(2, outputs.Count);
        MechanicalModelCurveFitOutput withoutVeOutput = Assert.Single(
            outputs,
            static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithoutViscoelasticEffect);

        Assert.Equal(6, sequentialTrace.Count);
        Assert.Equal((2, rampLength, CurveFitProfile.Automatic), sequentialTrace[0]);
        Assert.Equal((3, relaxLength, CurveFitProfile.Automatic), sequentialTrace[1]);
        Assert.Equal((3, postRampLength, CurveFitProfile.Standard), sequentialTrace[2]);
        Assert.Equal((2, fullCycleLength, CurveFitProfile.Standard), sequentialTrace[3]);
        Assert.Equal((3, postRampLength, CurveFitProfile.Standard), sequentialTrace[4]);
        Assert.Equal((5, fullCycleLength, CurveFitProfile.Standard), sequentialTrace[5]);

        double rSquared = withoutVeOutput.RSquared;
        bool recoveredHighRSquared = rSquared > 0.99;
        Assert.True(recoveredHighRSquared, $"Expected cascade R² > 0.99, got {rSquared:F6}.");
        Assert.Equal(3 + 4 + 5 + 6 + 7 + 8, withoutVeOutput.Iterations);

        FungConstitutiveParameters fitted = Assert.IsType<FungConstitutiveParameters>(withoutVeOutput.ConstitutiveParameters);
        Assert.Equal(trueA, fitted.ElasticStressConstant, 6);
        Assert.Equal(trueB, fitted.ElasticPowerConstant, 6);
        Assert.NotNull(fitted.ReducedRelaxationFunction);
        Assert.Equal(trueC, fitted.ReducedRelaxationFunction.RelaxationStiffness, 6);
        Assert.Equal(trueTau1, fitted.ReducedRelaxationFunction.FastRelaxationTime, 6);
        Assert.Equal(trueTau2, fitted.ReducedRelaxationFunction.SlowRelaxationTime, 6);

        Assert.Equal(5, withoutVeOutput.ConfidenceIntervals.Count);
        string[] expectedNames =
        [
            nameof(FungConstitutiveParameters.ElasticStressConstant),
            nameof(FungConstitutiveParameters.ElasticPowerConstant),
            nameof(ReducedRelaxationFunction.RelaxationStiffness),
            nameof(ReducedRelaxationFunction.FastRelaxationTime),
            nameof(ReducedRelaxationFunction.SlowRelaxationTime)
        ];

        for (int i = 0; i < expectedNames.Length; i++)
        {
            MechanicalModelParameterConfidenceInterval ci = withoutVeOutput.ConfidenceIntervals[i];
            Assert.Equal(i, ci.Index);
            Assert.Equal(expectedNames[i], ci.ParameterName);
            Assert.True(double.IsFinite(ci.Value));
            Assert.True(double.IsFinite(ci.LowerBound));
            Assert.True(double.IsFinite(ci.UpperBound));
        }
    }

    /// <summary>
    /// Verifies keep-best safety: when cascade stages return worse parameters or throw <see cref="InvalidOperationException"/>,
    /// <see cref="FungCurveFitterStep"/> completes without failing and retains the highest-<c>R²</c> candidate.
    /// </summary>
    [Fact]
    public async Task ExecuteAsync_CascadeThrowsOrReturnsWorseFit_RetainsBestRSquaredCandidate()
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
        int postRampLength = cycle[1].TimePoints.Length + cycle[2].TimePoints.Length + cycle[3].TimePoints.Length;
        int fullCycleLength = cycle[0].TimePoints.Length + postRampLength;

        const double baselineA = 2.2;
        const double baselineB = 10.5;
        const double baselineC = 0.35;
        const double baselineTau1 = 0.15;
        const double baselineTau2 = 250.0;

        int sequentialStepCount = 0;
        Mock<ICurveFitter> mockFitter = new();
        mockFitter
            .Setup(f => f.Fit(It.IsAny<CurveFitInput>()))
            .Returns((CurveFitInput inp) =>
            {
                int paramCount = inp.InitialParameters.Length;
                int sampleCount = inp.IndependentVariables[0].Length;

                // Baseline (a): ramp (2 params)
                if (sequentialStepCount == 0 && paramCount == 2)
                {
                    sequentialStepCount++;
                    return CreateMockFitOutput([baselineA, baselineB], rSquared: 0.995, iterations: 2);
                }

                // Baseline (b): relaxation (3 params)
                if (sequentialStepCount == 1 && paramCount == 3)
                {
                    sequentialStepCount++;
                    return CreateMockFitOutput([baselineC, baselineTau1, baselineTau2], rSquared: 0.995, iterations: 3);
                }

                // Level 1a: post-ramp G returns much worse parameters
                if (sequentialStepCount == 2 && paramCount == 3 && sampleCount == postRampLength)
                {
                    sequentialStepCount++;
                    return CreateMockFitOutput([1.8, 0.9, 12.0], rSquared: 0.995, iterations: 4);
                }

                // Level 1b: full-cycle (A, B) throws on both Standard and Automatic
                if (paramCount == 2 && sampleCount == fullCycleLength)
                    throw new InvalidOperationException("Simulated full-cycle elastic solver failure.");

                // Level 2: joint (A, B, G) throws when invoked from sequential cascade (with initial = baseline),
                // whereas global ConsiderWithViscoelasticEffect uses initial [estA, estB, estC, estTau1, estTau2].
                double initialADelta = Math.Abs(inp.InitialParameters[0] - baselineA);
                if (paramCount == 5 && initialADelta < 1e-9)
                    throw new InvalidOperationException("Simulated joint polish solver failure.");

                // Global ConsiderWithViscoelasticEffect fit
                return CreateMockFitOutput([trueA, trueB, trueC, trueTau1, trueTau2], rSquared: 0.999, iterations: 5);
            });

        await using FungCurveFitterStep step = new(calculator, mockFitter.Object, _goodnessOfFitCalculator, targetRSquared: 0.99);

        // Act
        List<MechanicalModelCurveFitOutput> outputs = await RunSequenceAsync(step, cycle);

        // Assert
        Assert.Equal(2, outputs.Count);
        MechanicalModelCurveFitOutput withoutVeOutput = Assert.Single(
            outputs,
            static o => o.RampTimeConsideration == RampTimeConsideration.ConsiderWithoutViscoelasticEffect);

        FungConstitutiveParameters retained = Assert.IsType<FungConstitutiveParameters>(withoutVeOutput.ConstitutiveParameters);
        Assert.Equal(baselineA, retained.ElasticStressConstant, 6);
        Assert.Equal(baselineB, retained.ElasticPowerConstant, 6);
        Assert.NotNull(retained.ReducedRelaxationFunction);
        Assert.Equal(baselineC, retained.ReducedRelaxationFunction.RelaxationStiffness, 6);
        Assert.Equal(baselineTau1, retained.ReducedRelaxationFunction.FastRelaxationTime, 6);
        Assert.Equal(baselineTau2, retained.ReducedRelaxationFunction.SlowRelaxationTime, 6);
        Assert.Equal(2 + 3 + 4, withoutVeOutput.Iterations);
        Assert.True(double.IsFinite(withoutVeOutput.RSquared));
    }
}
