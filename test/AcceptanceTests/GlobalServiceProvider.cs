using MelloSilveiraTools;
using MelloSilveiraTools.Core.Files.Models;
using MelloSilveiraTools.Core.Files.Providers;
using MelloSilveiraTools.Core.Files.Providers.Local;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.ResiliencePipelines;
using MelloSilveiraTools.Core.Services.Encryption;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Settings;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Mathematics;
using MelloSilveiraTools.Mathematics.Models.NumericalMethods;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Algorithms;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Factories;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Fung;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Maxwell;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.ModifiedSuperpositionMethod;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.Schapery;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter.SimplifiedFung;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Pipelines.Entities;
using MelloSilveiraTools.Plugins.Infrastructure;
using MelloSilveiraTools.Plugins.Infrastructure.Persistences;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Polly;

namespace AcceptanceTests;

/// <summary>
/// Central dependency injection container for all acceptance tests. 
/// Created exactly once per application domain (eliminates duplication across generic types).
/// </summary>
public static class GlobalServiceProvider
{
    public static ServiceProvider Provider { get; }

    static GlobalServiceProvider()
    {
        string dbConnectionString = Environment.GetEnvironmentVariable("TEST_DB_CONNECTION_STRING") ?? "Host=localhost;Database=tests;Username=postgres;Password=postgres";
        string pluginsDir = Environment.GetEnvironmentVariable("TEST_PLUGINS_DIRECTORY") ?? Path.Combine(AppContext.BaseDirectory, "plugins");
        string storageDir = Environment.GetEnvironmentVariable("TEST_STORAGE_DIRECTORY") ?? Path.Combine(AppContext.BaseDirectory, "storage");

        if (!Directory.Exists(pluginsDir))
        {
            Directory.CreateDirectory(pluginsDir);
        }

        if (!Directory.Exists(storageDir))
        {
            Directory.CreateDirectory(storageDir);
        }

        IServiceCollection services = new ServiceCollection();
        services.AddLogging();
        services.AddToolsServices(
            defaultResiliencePipelineSettings: new ResiliencePipelineSettings
            {
                BackoffType = DelayBackoffType.Constant,
                DelayInMilliseconds = 100,
                MaxRetryAttempts = 3,
                UseJitter = false
            },
            databaseSettings: new DatabaseSettings
            {
                ConnectionString = dbConnectionString,
                UnitOperationTimeoutInMilliseconds = 30000,
                BulkOperationTimeoutInMilliseconds = 120000
            },
            encryptionSettings: new EncryptionSettings
            {
                SaltSize = 16,
                HashSize = 32,
                Iterations = 100_000
            },
            pluginSettings: new PluginSettings
            {
                StorageProvider = StorageProvider.Local,
                Directory = pluginsDir,
                DefaultCacheTarget = PluginCacheTargets.File,
                PollInterval = TimeSpan.FromSeconds(30),
                PreviousVersionRetention = TimeSpan.FromHours(24),
                MaxPluginSizeBytes = 10L * 1024 * 1024,
                MaxPendingSubmissionsPerUser = 5
            },
            fileStorageSettings: new FileStorageSettings
            {
                Local = new LocalFileStorageSettings { BaseDirectory = storageDir }
            },
            curveFitterOptions: new CurveFitterSettings
            {
                DefaultCurveFitter = CurveFitterType.Alglib
            },
            parametricSweepSettings: new ParametricSweepSettings
            {
                IngestionBufferCapacity = 100
            },
            mathematicsSettings: new MathematicsSettings
            {
                DefaultRootFindingAlgorithm = RootFindingAlgorithm.BrentMethod,
                DefaultDifferentialEquationMethodType = DifferentialEquationMethodType.NewmarkBeta,
                DefaultIntegrationMethodType = IntegrationMethodType.GaussLegendre
            },
            addMechanicalModels: true);

        services.AddSingleton(provider => provider.GetRequiredKeyedService<IFileStorageService>(StorageProvider.Local));

        Mock<IRepository> repositoryMock = new();
        repositoryMock
            .Setup(r => r.TryInsertAsync(It.IsAny<ParametricSweepEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.CreateSuccessOk(1L));
        repositoryMock
            .Setup(r => r.TryInsertAsync(It.IsAny<StorageEntryMetadataEntity>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(Result.CreateSuccessOk(1L));
        services.AddSingleton(repositoryMock.Object);

        services.AddSingleton<AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps.RealSpecimenSegmentLoader>();
        services.AddSingleton<AcceptanceTests.MechanicalOfMaterials.Optimizations.CurveFitterSteps.CurveFitForwardValidator>();
        services.AddTransient(sp => sp.GetRequiredKeyedService<ICurveFitter>(CurveFitterType.Alglib));
        services.AddTransient(sp => (MaxwellCurveFitterStep)sp.GetRequiredService<MechanicalModelStepFactory>().CreateCurveFitterStep(nameof(MechanicalModel.Maxwell), [SegmentType.Relaxation], CurveFitterType.Alglib, 0.90).Step);
        services.AddTransient(sp => (FungCurveFitterStep)sp.GetRequiredService<MechanicalModelStepFactory>().CreateCurveFitterStep(nameof(MechanicalModel.Fung), [SegmentType.Ramp, SegmentType.Relaxation], CurveFitterType.Alglib, 0.90).Step);
        services.AddTransient(sp => (SimplifiedFungCurveFitterStep)sp.GetRequiredService<MechanicalModelStepFactory>().CreateCurveFitterStep(nameof(MechanicalModel.SimplifiedFung), [SegmentType.Ramp, SegmentType.Relaxation], CurveFitterType.Alglib, 0.90).Step);
        services.AddTransient(sp => (SchaperyCurveFitterStep)sp.GetRequiredService<MechanicalModelStepFactory>().CreateCurveFitterStep(nameof(MechanicalModel.Schapery), [SegmentType.Ramp, SegmentType.Relaxation], CurveFitterType.Alglib, 0.90).Step);
        services.AddTransient(sp => (ModifiedSuperpositionMethodCurveFitterStep)sp.GetRequiredService<MechanicalModelStepFactory>().CreateCurveFitterStep(nameof(MechanicalModel.ModifiedSuperpositionMethod), [SegmentType.Ramp, SegmentType.Relaxation], CurveFitterType.Alglib, 0.90).Step);

        Provider = services.BuildServiceProvider();
    }
}
