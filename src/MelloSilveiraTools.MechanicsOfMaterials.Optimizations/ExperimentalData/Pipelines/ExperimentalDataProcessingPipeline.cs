using MelloSilveiraTools.Core.Files.Providers;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Pipelines;
using MelloSilveiraTools.Core.Pipelines.Dataflow;
using MelloSilveiraTools.Core.Pipelines.Models;
using MelloSilveiraTools.Core.Providers;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Mathematics.NumericalMethods.Differentiations;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Calculators.MechanicalModels.TypeResolvers;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Factories;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Steps.CurveFitter;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines;

/// <summary>
/// Service responsible for orchestrating the ingestion, validation, and physical phase segmentation of experimental raw data streams.
/// </summary>
/// <param name="loggerFactory">The logger factory for creating step-specific loggers.</param>
/// <param name="differentiation">Numerical differentiation provider used for segment classification.</param>
/// <param name="fileStorageService">The file storage service used for file writing steps.</param>
/// <param name="mechanicalModelCalculatorFactory">Factory resolving mechanical model calculators.</param>
/// <param name="mechanicalModelStepFactory">Factory resolving model-specific curve fitter steps.</param>
/// <param name="repository">Database repository provider for persisting curve fits and simulations.</param>
/// <param name="pipelineFactory">Factory responsible for bootstrapping Dataflow execution topologies.</param>
/// <param name="serviceLocator">Service locator resolving keyed model type resolvers.</param>
/// <param name="settings">Pipeline configuration settings and step options.</param>
public sealed class ExperimentalDataProcessingPipeline(
    ILoggerFactory loggerFactory,
    IDifferentiation differentiation,
    IFileStorageService fileStorageService,
    IMechanicalModelCalculatorFactory mechanicalModelCalculatorFactory,
    MechanicalModelStepFactory mechanicalModelStepFactory,
    IRepository repository,
    PipelineFactory pipelineFactory,
    ServiceLocator serviceLocator,
    ExperimentalDataSettings settings)
    : IPipeline<ExperimentalDataProcessingInput, string>
{
    /// <inheritdoc />
    public async Task<Result<string>> ProcessAsync(ExperimentalDataProcessingInput input, CancellationToken cancellationToken = default)
    {
        pipelineFactory.EnsureProgressChannel(input.Identifier);
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);

        try
        {
            ILogger<ExperimentalDataProcessingPipeline> logger = loggerFactory.CreateLogger<ExperimentalDataProcessingPipeline>();

            IMechanicalModelTypeResolver mechanicalModelTypeResolver = serviceLocator.GetRequiredKeyedService<IMechanicalModelTypeResolver>(input.MechanicalModelName);

            ExperimentalDataSegmenterStep segmenterStep = new(loggerFactory.CreateLogger<ExperimentalDataSegmenterStep>(), differentiation, fileStorageService);
            (string experimentalDataFileLocation, ExperimentalDataFileWriterStep experimentalDataFileWriterStep) = await ExperimentalDataFileWriterStep.CreateAsync(fileStorageService, input.Identifier, cancellationToken).ConfigureAwait(false);
            ExperimentalDataDownsamplerStep downsamplerStep = new(input.DownsamplingSkipTimeStep);
            CurveCycleBuilderStep curveCycleBuilderStep = new();
            IMechanicalModelCurveFitterStep curveFitterStep = mechanicalModelStepFactory.CreateCurveFitterStep(input.MechanicalModelName, input.CurveFitterType, input.TargetRSquared, input.ConfidenceLevel, input.CoarseTimeStepScales);
            CurveFitOutputIdentifierBuilderStep curveFitOutputIdentifierBuilderStep = new();
            MechanicalModelSimulationStep mechanicalModelSimulationStep = new(fileStorageService, mechanicalModelTypeResolver, mechanicalModelCalculatorFactory, input.Identifier, input.SimulationTimeStep, input.FinalSimulationTime, input.AsymptoteConsecutivePointsThreshold);
            CurveFitOutputPersistenceStep curveFitPersistenceStep = new(loggerFactory.CreateLogger<CurveFitOutputPersistenceStep>(), repository, input.Identifier, input.MechanicalModelName);
            MechanicalModelOutputPersistenceStep mechanicalModelOutputPersistenceStep = new(loggerFactory.CreateLogger<MechanicalModelOutputPersistenceStep>(), fileStorageService, repository, input.Identifier, input.MechanicalModelName);

            PipelineStepOptions fileWriterOptions = ResolveSequentialStepOptions(logger, nameof(ExperimentalDataFileWriterStep), settings.FileWriterOptions);
            PipelineStepOptions segmentBuilderOptions = ResolveSequentialStepOptions(logger, nameof(CurveCycleBuilderStep), settings.SegmentBuilderOptions);
            PipelineStepOptions curveFitterOptions = ResolveSequentialStepOptions(logger, curveFitterStep.GetType().Name, settings.CurveFitterOptions);

            IDataflowPipeline<ExperimentalDataSegmenterInput> pipeline = pipelineFactory
                .CreateDataflow<ExperimentalDataSegmenterInput>(logger, input.Identifier, initialBufferSize: settings.IngestionBufferCapacity, cancellationToken: cancellationToken)
                .WithLoggingErrors()
                .AddStep(segmenterStep, settings.SegmenterOptions)
                .AddBroadcastStep(experimentalDataFileWriterStep, options: fileWriterOptions)
                .AddStep(downsamplerStep, PipelineStepOptions.Synchronous)
                .AddStep(curveCycleBuilderStep, segmentBuilderOptions)
                .AddDataMapping(cycle => cycle.Filter(input.TargetSegments), segmentBuilderOptions)
                .AddFilterStep(static cycle => cycle is not null, segmentBuilderOptions)
                .AddDataMapping(static cycle => cycle!, segmentBuilderOptions)
                .Apply(branch => curveFitterStep switch
                {
                    ISingleCycleCurveFitterStep single => branch.AddStep(single, curveFitterOptions),
                    IMultiCycleCurveFitterStep multi => branch.AddCollectAllStep(segmentBuilderOptions).AddStep(multi, curveFitterOptions),
                    _ => throw new NotSupportedException($"Unsupported curve fitter step '{curveFitterStep.GetType().Name}'.")
                })
                .Fork(
                    originalBranch => originalBranch,
                    identifierBranch => identifierBranch.AddStep(curveFitOutputIdentifierBuilderStep),
                    simulationBranch => simulationBranch.AddStep(mechanicalModelSimulationStep, settings.SimulationInputBuilderOptions)
                )
                .AddBroadcastStep(curveFitPersistenceStep, t => (t.Item2, t.Item1), settings.PersistanceOptions)
                .AddDataMapping(t => new MechanicalModelOutputPersistenceInput(
                    experimentalDataFileLocation,
                    CurveFitOutputIdentifier: t.Item2,
                    t.Item3.AsymptoteTime,
                    t.Item3.DeltaOutput,
                    t.Item3.OutputFileMetadata)
                )
                .AddStep(mechanicalModelOutputPersistenceStep, settings.PersistanceOptions)
                .BuildTerminal();

            await using (pipeline)
            {
                bool accepted = await pipeline.SendAsync(input.ToSegmenterInput(), cancellationToken).ConfigureAwait(false);
                if (!accepted)
                {
                    logger.LogError("Failed to ingest experimental data into the processing pipeline. Input: {@Input}", input);
                    pipelineFactory.CompleteProgressChannel(input.Identifier);
                    return Result.CreateBadRequest("Failed to ingest experimental data into the processing pipeline.");
                }

                pipeline.Complete();
                await pipeline.Completion.ConfigureAwait(false);
            }

            return input.Identifier;
        }
        catch (Exception ex)
        {
            pipelineFactory.CompleteProgressChannel(input.Identifier, ex);
            throw;
        }
    }

    private static PipelineStepOptions ResolveSequentialStepOptions(ILogger logger, string stepName, PipelineStepOptions options)
    {
        if (options.MaxWorkers != 1 || !options.KeepOrder)
        {
            logger.LogWarning(
                "Invalid pipeline step configuration detected for '{StepName}': MaxWorkers={MaxWorkers} and KeepOrder={KeepOrder} are invalid for this step and are being overridden to MaxWorkers=1 and KeepOrder=true to preserve sequential ordering.",
                stepName,
                options.MaxWorkers,
                options.KeepOrder);

            return options with { MaxWorkers = 1, KeepOrder = true };
        }

        return options;
    }
}
