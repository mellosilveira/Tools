using MelloSilveiraTools.Core;
using MelloSilveiraTools.Core.Caching;
using MelloSilveiraTools.Core.Files.Models;
using MelloSilveiraTools.Core.Files.Providers;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.ResiliencePipelines;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Mathematics;
using MelloSilveiraTools.Mathematics.Functions;
using MelloSilveiraTools.Mathematics.Models;
using MelloSilveiraTools.Mathematics.Models.NumericalMethods;
using MelloSilveiraTools.MechanicsOfMaterials;
using MelloSilveiraTools.MechanicsOfMaterials.Caching;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.TypeResolvers;
using MelloSilveiraTools.MechanicsOfMaterials.Commands.MechanicalModels.Get;
using MelloSilveiraTools.MechanicsOfMaterials.Commands.SpecimenAnalysis;
using MelloSilveiraTools.MechanicsOfMaterials.Converters.MechanicalParameter;
using MelloSilveiraTools.MechanicsOfMaterials.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Elasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels.Viscoelasticity.Linear.Maxwell;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using System.Text.Json;

namespace UnitTests.MechanicsOfMaterials.Calculators.MechanicalModels;

/// <summary>
/// Unit tests for <see cref="MechanicalModelCalculatorFacade"/>, <see cref="MechanicalModelCalculatorFactory"/>,
/// and <see cref="MechanicalModelTypeCache"/>.
/// </summary>
public sealed class MechanicalModelCalculatorFacadeAndCacheTests
{
    private static ServiceProvider BuildProvider()
    {
        ServiceCollection services = new();
        services.AddLogging();
        services.AddCoreServices(new ResiliencePipelineSettings
        {
            BackoffType = Polly.DelayBackoffType.Constant,
            DelayInMilliseconds = 10,
            MaxRetryAttempts = 1,
            UseJitter = false
        });
        services.AddMathematicsServices(new MathematicsSettings
        {
            DefaultRootFindingAlgorithm = RootFindingAlgorithm.BrentMethod,
            DefaultDifferentialEquationMethodType = DifferentialEquationMethodType.NewmarkBeta,
            DefaultIntegrationMethodType = IntegrationMethodType.GaussLegendre
        });
        services.AddMechanicsOfMaterialsServices(addMechanicalModels: true);
        return services.BuildServiceProvider();
    }

    private sealed record CustomDerivedMechanicalModelInput : MechanicalModelInput
    {
        public required ElasticConstitutiveParameters ConstitutiveParameters { get; init; }
    }

    private sealed class DummyVoidTarget
    {
        public int Calls { get; private set; }
        public DummyVoidTarget(int seed) => Calls = seed;
        public void Ping(string _) => Calls++;
    }

    [Fact]
    public void Facade_ExecutesCalculateAndDirectMethodsAcrossAllRouteCombinations()
    {
        using ServiceProvider provider = BuildProvider();
        IMechanicalModelCalculatorFactory factory = provider.GetRequiredService<IMechanicalModelCalculatorFactory>();

        SpecimenParameter specimen = new(false, false, 0.0, 0.1, 0.0001, Vector3D.Empty);
        ElasticConstitutiveParameters elasticParams = new() { YoungModulus = 200.0 };

        // 1. Direct methods via name-only facade
        IMechanicalModelCalculatorFacade directFacade = factory.CreateCalculatorFacade(nameof(MechanicalModel.Elastic));
        GenericMechanicalModelInput directInput = new()
        {
            MechanicalModelName = nameof(MechanicalModel.Elastic),
            AcceptedStrainRange = new AcceptedRange(-1.0, 1.0),
            RampTimeConsideration = RampTimeConsideration.Disregard,
            ConstitutiveParameters = elasticParams,
            Specimen = specimen,
            Strain = new MechanicalParameter(0.1),
            Stress = new MechanicalParameter(20.0)
        };

        Assert.Equal(20.0, directFacade.CalculateStress(directInput, 0.0), 6);
        Assert.Equal(0.1, directFacade.CalculateStrain(directInput, 0.0), 6);
        Assert.Equal(2000.0, directFacade.CalculateForce(directInput, 0.0), 6);
        Assert.Equal(0.01, directFacade.CalculateDisplacement(directInput, 0.0), 6);

        // 2. ForceDisplacement + Relaxation using CreateCalculatorFacade(resolver, input)
        GenericMechanicalModelInput fdRelaxInput = directInput with
        {
            LoadResponseRelationship = LoadResponseRelationship.ForceDisplacement,
            ViscoelasticEffect = ViscoelasticEffect.Relaxation
        };
        IMechanicalModelCalculatorFacade fdRelaxFacade = factory.CreateCalculatorFacade(new ElasticModelTypeResolver(), fdRelaxInput);
        ElasticModelOutput fdRelaxOut = Assert.IsType<ElasticModelOutput>(fdRelaxFacade.Calculate(0.0));
        Assert.Equal(0.01, fdRelaxOut.Displacement!.Value, 6);

        // 3. StressStrain + Relaxation (Maxwell to exercise ParameterCalculation + attribute filtering)
        GenericMechanicalModelInput ssRelaxInput = new()
        {
            MechanicalModelName = nameof(MechanicalModel.Maxwell),
            LoadResponseRelationship = LoadResponseRelationship.StressStrain,
            ViscoelasticEffect = ViscoelasticEffect.Relaxation,
            RampTimeConsideration = RampTimeConsideration.Disregard,
            ConstitutiveParameters = new MaxwellConstitutiveParameters { Stiffness = 100.0, Viscosity = 200.0 },
            Strain = new MechanicalParameter(0.1, new PolynomialFunction([0.0, 0.01]))
        };
        IMechanicalModelCalculatorFacade ssRelaxFacade = factory.CreateCalculatorFacade(ssRelaxInput);
        MaxwellModelOutput maxwellOut = Assert.IsType<MaxwellModelOutput>(ssRelaxFacade.Calculate(1.0));
        Assert.Equal(2.0, maxwellOut.RelaxationTime!.Value, 6);

        // 4. ViscoelasticEffect.Creep is rejected at property init
        Assert.Throws<NotSupportedException>(() => directInput with
        {
            LoadResponseRelationship = LoadResponseRelationship.ForceDisplacement,
            ViscoelasticEffect = ViscoelasticEffect.Creep
        });
        Assert.Throws<NotSupportedException>(() => directInput with
        {
            LoadResponseRelationship = LoadResponseRelationship.StressStrain,
            ViscoelasticEffect = ViscoelasticEffect.Creep
        });

        // 5. Invalid combination & null input
        IMechanicalModelTypeCache cache = provider.GetRequiredService<IMechanicalModelTypeCache>();
        Assert.Throws<ArgumentNullException>(() => new MechanicalModelCalculatorFacade(
            new MechanicalParameterConverter(),
            cache,
            typeof(ElasticModelOutput),
            new MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Elasticity.ElasticModelCalculator(
                new MechanicalParameterConverter(),
                new MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms.BrentMethod(NullLogger<MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms.BrentMethod>.Instance)),
            null!));
        Assert.Throws<ArgumentOutOfRangeException>(() => factory.CreateCalculatorFacade(directInput with
        {
            LoadResponseRelationship = (LoadResponseRelationship)999
        }));
    }

    [Fact]
    public void MechanicalModelTypeCache_CoversConstructorParamsVoidMethodsAndConversionErrors()
    {
        using ServiceProvider provider = BuildProvider();
        MechanicalModelTypeCache cache = new(provider.GetRequiredService<ISingleLevelCache>());

        Assert.Equal([typeof(int)], cache.GetOrAddConstructorParameterTypes(typeof(DummyVoidTarget)));

        DummyVoidTarget target = new(5);
        Func<object, object?[], object> voidInvoker = cache.GetOrAddMethodInvoker(typeof(DummyVoidTarget), nameof(DummyVoidTarget.Ping));
        object result = voidInvoker(target, ["hi"]);
        Assert.Null(result);
        Assert.Equal(6, target.Calls);

        // Mismatched ConstitutiveParameters inside GenericMechanicalModelInput triggers InvalidCastException
        Func<object, object?[], object> stressInvoker = cache.GetOrAddMethodInvoker(
            typeof(MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Elasticity.ElasticModelCalculator),
            nameof(IMechanicalModelCalculator<>.CalculateStress));

        GenericMechanicalModelInput mismatched = new()
        {
            MechanicalModelName = nameof(MechanicalModel.Maxwell),
            RampTimeConsideration = RampTimeConsideration.Disregard,
            ConstitutiveParameters = new MaxwellConstitutiveParameters { Stiffness = 10, Viscosity = 20 },
            Strain = new MechanicalParameter(0.1)
        };
        MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.Elasticity.ElasticModelCalculator elasticCalc = new(
            new MechanicalParameterConverter(),
            new MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms.BrentMethod(
                NullLogger<MelloSilveiraTools.Mathematics.NumericalMethods.RootFindingAlgorithms.BrentMethod>.Instance));
        Assert.Throws<InvalidCastException>(() => stressInvoker(
            elasticCalc,
            [mismatched, 0.0]));

        // Passing null MechanicalModelInput returns null (hits ConvertMechanicalModelInput null guard before deref)
        Assert.Throws<NullReferenceException>(() => stressInvoker(
            elasticCalc,
            [null, 0.0]));

        // Passing custom MechanicalModelInput subclass (non-generic baseInput branch) and invalid cast branches
        CustomDerivedMechanicalModelInput customDerived = new()
        {
            MechanicalModelName = nameof(MechanicalModel.Elastic),
            RampTimeConsideration = RampTimeConsideration.Disregard,
            ConstitutiveParameters = new ElasticConstitutiveParameters { YoungModulus = 200.0 },
            Strain = new MechanicalParameter(0.1)
        };
        double customStress = Assert.IsType<double>(stressInvoker(
            elasticCalc,
            [customDerived, 0.0]));
        Assert.Equal(20.0, customStress, 6);

        Assert.Throws<InvalidCastException>(() => stressInvoker(
            elasticCalc,
            ["not-an-input", 0.0]));
    }

    [Fact]
    public async Task ExecuteSpecimenAnalysisCommand_ExecutesAllBuiltInModelExamplesSuccessfully()
    {
        Mock<IFileStorageService> storageMock = new();
        storageMock
            .Setup(s => s.CreateWriteTimebasedAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => (new MemoryStream(), "out/spec.csv"));
        storageMock
            .Setup(s => s.GetMetadataAsync("out/spec.csv", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new StorageEntryMetadata(StorageProvider.Local, StorageEntryType.File, "out/spec.csv", "out", string.Empty, 128, DateTimeOffset.UtcNow, "spec.csv"));

        Mock<IRepository> repositoryMock = new();
        repositoryMock
            .Setup(r => r.InsertAsync(It.IsAny<StorageEntryMetadataEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(42L);

        ServiceCollection services = new();
        services.AddLogging();
        services.AddCoreServices(new ResiliencePipelineSettings
        {
            BackoffType = Polly.DelayBackoffType.Constant,
            DelayInMilliseconds = 10,
            MaxRetryAttempts = 1,
            UseJitter = false
        });
        services.AddMathematicsServices(new MathematicsSettings
        {
            DefaultRootFindingAlgorithm = RootFindingAlgorithm.BrentMethod,
            DefaultDifferentialEquationMethodType = DifferentialEquationMethodType.NewmarkBeta,
            DefaultIntegrationMethodType = IntegrationMethodType.GaussLegendre
        });
        services.AddMechanicsOfMaterialsServices(addMechanicalModels: true);
        services.AddSingleton(storageMock.Object);
        services.AddSingleton(repositoryMock.Object);

        await using ServiceProvider provider = services.BuildServiceProvider();
        GetMechanicalModelsCommand getModels = provider.GetRequiredService<GetMechanicalModelsCommand>();
        ExecuteSpecimenAnalysisCommand executeAnalysis = provider.GetRequiredService<ExecuteSpecimenAnalysisCommand>();

        ListedResult<MechanicalModelMetadata> models = await getModels.ExecuteAsync();
        Assert.True(models.Success);
        Assert.NotNull(models.Data);
        Assert.Equal(6, models.Data.Count);

        foreach (MechanicalModelMetadata model in models.Data)
        {
            using JsonDocument doc = JsonDocument.Parse(model.ConstitutiveParameters.ToJsonString());
            Result<ExecuteSpecimenAnalysisResultData> result = await executeAnalysis.ExecuteAsync(new ExecuteSpecimenAnalysisRequest
            {
                MechanicalModelName = model.MechanicalModelName,
                AnalysisParameter = new AnalysisParameter
                {
                    InitialDependentMechanicalParameterValue = 0.0,
                    IndependentMechanicalParameter = new MechanicalParameter(0.05)
                },
                LoadResponseRelationship = LoadResponseRelationship.StressStrain,
                ViscoelasticEffect = ViscoelasticEffect.Relaxation,
                RampTimeConsideration = RampTimeConsideration.Disregard,
                InitialTime = 0.0,
                TimeStep = 0.5,
                FinalTime = 2.0,
                ConstitutiveParameters = doc.RootElement.Clone()
            });

            Assert.True(result.Success, $"{model.MechanicalModelName} failed: {result.JoinedMessages}");
            Assert.NotNull(result.Data);
            Assert.Equal(0.05, result.Data.DeltaOutput.InitialOutput.Strain);
        }
    }
}
