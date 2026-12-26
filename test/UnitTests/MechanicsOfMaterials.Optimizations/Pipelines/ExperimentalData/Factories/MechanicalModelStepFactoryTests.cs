using MelloSilveiraTools.Core.Providers;
using MelloSilveiraTools.Core.Providers.Dynamics;
using MelloSilveiraTools.Mathematics.Factories.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.Statistics;
using MelloSilveiraTools.Mathematics.Statistics.GoodnessOfFit;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.NonLinear.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.NonLinear.Schapery;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.Fung;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Viscoelasticity.QuasiLinear.SimplifiedFung;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.MathematicalFunctions;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Factories;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.QuasiLinear;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Schapery;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace UnitTests.MechanicsOfMaterials.Optimizations.Pipelines.ExperimentalData.Factories;

/// <summary>
/// Unit tests for <see cref="MechanicalModelStepFactory"/> covering creation of Maxwell, Fung, SimplifiedFung, Schapery,
/// and ModifiedSuperpositionMethod curve fitter steps across all supported segment combinations.
/// </summary>
public sealed class MechanicalModelStepFactoryTests
{
    private readonly Mock<IMaxwellModelCalculator> _maxwellCalculatorMock = new();
    private readonly Mock<IFungModelCalculator> _fungCalculatorMock = new();
    private readonly Mock<ISimplifiedFungModelCalculator> _simplifiedFungCalculatorMock = new();
    private readonly Mock<ISchaperyModelCalculator> _schaperyCalculatorMock = new();
    private readonly Mock<IModifiedSuperpositionMethodCalculator> _msmCalculatorMock = new();

    private MechanicalModelStepFactory CreateFactory()
    {
        ServiceCollection services = new();
        services.AddLogging();
        CurveFitterSettings fitterSettings = new();
        services.AddSingleton(fitterSettings);
        StatisticsCalculator statisticsCalculator = new();
        GoodnessOfFitCalculator goodnessOfFitCalculator = new(statisticsCalculator);
        MathNetCurveFitter mathNetCurveFitter = new(goodnessOfFitCalculator);
        services.AddSingleton<IStatisticsCalculator>(statisticsCalculator);
        services.AddSingleton<IGoodnessOfFitCalculator>(goodnessOfFitCalculator);
        services.AddKeyedSingleton<ICurveFitter, AlglibCurveFitter>(CurveFitterType.Alglib);
        services.AddKeyedSingleton<ICurveFitter, MathNetCurveFitter>(CurveFitterType.MathNet);
        services.AddKeyedSingleton<IFunctionCurveFitter>(FunctionType.Logarithmic, (_, _) => new LogarithmicCurveFitter(mathNetCurveFitter));
        services.AddKeyedSingleton<IFunctionCurveFitter>(FunctionType.Exponential, (_, _) => new ExponentialCurveFitter(mathNetCurveFitter));
        services.AddKeyedSingleton<IFunctionCurveFitter>(FunctionType.Polynomial, (_, _) => new PolynomialCurveFitter(goodnessOfFitCalculator, mathNetCurveFitter));
        services.AddSingleton<IDynamicServiceProvider, InMemoryDynamicServiceProvider>();
        services.AddSingleton<ServiceLocator>();
        services.AddSingleton<FunctionFactory>();
        services.AddSingleton<FunctionCurveFitterFactory>();
        services.AddSingleton(_maxwellCalculatorMock.Object);
        services.AddSingleton(_fungCalculatorMock.Object);
        services.AddSingleton(_simplifiedFungCalculatorMock.Object);
        services.AddSingleton(_schaperyCalculatorMock.Object);
        services.AddSingleton(_msmCalculatorMock.Object);

        ServiceProvider serviceProvider = services.BuildServiceProvider();
        ServiceLocator serviceLocator = serviceProvider.GetRequiredService<ServiceLocator>();

        return new MechanicalModelStepFactory(NullLoggerFactory.Instance, goodnessOfFitCalculator, serviceLocator);
    }

    /// <summary>
    /// Verifies QLV models (Fung and SimplifiedFung) return their unified step across [Ramp, Relaxation] and [Ramp, Relaxation, Descent, Recovery].
    /// </summary>
    [Theory]
    [InlineData(nameof(MechanicalModel.Fung), typeof(FungCurveFitterStep), CurveFitterType.Alglib, 0.95, 0.99)]
    [InlineData(nameof(MechanicalModel.Fung), typeof(FungCurveFitterStep), CurveFitterType.MathNet, 0.92, 0.90)]
    [InlineData(nameof(MechanicalModel.SimplifiedFung), typeof(SimplifiedFungCurveFitterStep), CurveFitterType.Alglib, 0.94, 0.95)]
    public void CreateCurveFitterStep_QlvSupportedCombinations_ReturnsExpectedStep(
        string modelName,
        Type expectedStepType,
        CurveFitterType fitterType,
        double targetRSquared,
        double confidenceLevel)
    {
        MechanicalModelStepFactory factory = CreateFactory();

        IMechanicalModelCurveFitterStep rampRelax = factory.CreateCurveFitterStep(modelName, [SegmentType.Ramp, SegmentType.Relaxation], fitterType, targetRSquared, confidenceLevel).Step;
        IMechanicalModelCurveFitterStep fullCycle = factory.CreateCurveFitterStep(modelName, [SegmentType.Ramp, SegmentType.Relaxation, SegmentType.Descent, SegmentType.Recovery], fitterType, targetRSquared, confidenceLevel).Step;

        Assert.IsType(expectedStepType, rampRelax);
        Assert.IsType(expectedStepType, fullCycle);
        MechanicalModelCurveFitterStepBase typedStep = Assert.IsAssignableFrom<MechanicalModelCurveFitterStepBase>(rampRelax);
        Assert.Equal(targetRSquared, typedStep.TargetRSquared);
        Assert.Equal(confidenceLevel, typedStep.ConfidenceLevel);
    }

    /// <summary>
    /// Verifies Maxwell, Schapery, and ModifiedSuperpositionMethod accept [Ramp], [Relaxation], [Ramp, Relaxation], and multi-phase combinations.
    /// </summary>
    [Theory]
    [InlineData(nameof(MechanicalModel.Maxwell), typeof(MaxwellCurveFitterStep))]
    [InlineData(nameof(MechanicalModel.Schapery), typeof(SchaperyCurveFitterStep))]
    [InlineData(nameof(MechanicalModel.ModifiedSuperpositionMethod), typeof(ModifiedSuperpositionMethodCurveFitterStep))]
    public void CreateCurveFitterStep_NonQlvSupportedCombinations_ReturnsExpectedStep(string modelName, Type expectedType)
    {
        MechanicalModelStepFactory factory = CreateFactory();

        IMechanicalModelCurveFitterStep rampOnly = factory.CreateCurveFitterStep(modelName, [SegmentType.Ramp], CurveFitterType.Alglib, 0.95, 0.95).Step;
        IMechanicalModelCurveFitterStep relaxationOnly = factory.CreateCurveFitterStep(modelName, [SegmentType.Relaxation], CurveFitterType.MathNet, 0.93, 0.90).Step;
        IMechanicalModelCurveFitterStep coupled = factory.CreateCurveFitterStep(modelName, [SegmentType.Ramp, SegmentType.Relaxation], CurveFitterType.Alglib, 0.95).Step;
        IMechanicalModelCurveFitterStep fullCycle = factory.CreateCurveFitterStep(modelName, [SegmentType.Ramp, SegmentType.Relaxation, SegmentType.Descent, SegmentType.Recovery], CurveFitterType.Alglib, 0.95).Step;

        Assert.IsType(expectedType, rampOnly);
        Assert.IsType(expectedType, relaxationOnly);
        Assert.IsType(expectedType, coupled);
        Assert.IsType(expectedType, fullCycle);
        MechanicalModelCurveFitterStepBase typedRampOnly = Assert.IsAssignableFrom<MechanicalModelCurveFitterStepBase>(rampOnly);
        MechanicalModelCurveFitterStepBase typedRelaxOnly = Assert.IsAssignableFrom<MechanicalModelCurveFitterStepBase>(relaxationOnly);
        Assert.Equal(0.95, typedRampOnly.TargetRSquared);
        Assert.Equal(0.90, typedRelaxOnly.ConfidenceLevel);
    }

    /// <summary>
    /// Verifies that unknown mechanical model names throw ArgumentException.
    /// </summary>
    [Fact]
    public void CreateCurveFitterStep_UnsupportedConfiguration_ThrowsArgumentException()
    {
        MechanicalModelStepFactory factory = CreateFactory();

        Assert.Throws<ArgumentException>(() => factory.CreateCurveFitterStep("UnknownModel", [SegmentType.Relaxation], CurveFitterType.Alglib, 0.95));
    }
}
