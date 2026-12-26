using MelloSilveiraTools.Core.Commands;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Pipelines;
using MelloSilveiraTools.Core.Pipelines.Notifiers;
using MelloSilveiraTools.Core.Validators;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.Models;
using Microsoft.Extensions.Logging;
using System.Runtime.CompilerServices;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process.Batch;

/// <summary>
/// Executes the experimental data processing and optimization pipeline across multiple file groups either sequentially or in parallel.
/// </summary>
/// <param name="logger">Structured logger instance for telemetry and diagnostic logging.</param>
/// <param name="progressNotifier">Pipeline progress notifier whose channels are pre-allocated prior to background scheduling.</param>
/// <param name="pipeline">Canonical experimental data processing pipeline implementation.</param>
/// <param name="validator">Validator for the batch request payload.</param>
/// <param name="groupLocationResolver">Storage location resolver supporting ID-based group inputs.</param>
public class ExecuteBatchExperimentalDataPipeline(
    ILogger<ExecuteBatchExperimentalDataPipeline> logger,
    IPipelineProgressNotifier progressNotifier,
    IPipeline<ExperimentalDataProcessingInput, string> pipeline,
    IValidator<ExecuteBatchExperimentalDataPipelineRequest> validator,
    ExperimentalDataGroupLocationResolver groupLocationResolver)
    : CommandBaseWithData<ExecuteBatchExperimentalDataPipelineRequest, IAsyncEnumerable<string>>(validator)
{
    /// <inheritdoc/>
    protected override Task<Result<IAsyncEnumerable<string>>> ExecuteCommandAsync(ExecuteBatchExperimentalDataPipelineRequest request, CancellationToken cancellationToken = default)
    {
        IAsyncEnumerable<string> identifiers = ExecutePipelinesAsync(request, cancellationToken);
        return Task.FromResult(Result.CreateSuccessAccepted(identifiers));
    }

    private async IAsyncEnumerable<string> ExecutePipelinesAsync(ExecuteBatchExperimentalDataPipelineRequest request, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        int maxDegreeOfParallelism = request.ExecutionMode == PipelineExecutionMode.Sequential ? 1 : request.MaxDegreeOfParallelism ?? Environment.ProcessorCount;
        SemaphoreSlim semaphoreSlim = new(maxDegreeOfParallelism, maxDegreeOfParallelism);

        foreach (ExperimentalDataGroupRequest group in request.Groups)
        {
            string? strainLocation = group.StrainFileLocation;
            string? stressLocation = group.StressFileLocation;

            if (string.IsNullOrWhiteSpace(strainLocation) || string.IsNullOrWhiteSpace(stressLocation))
            {
                Result<(string StrainFileLocation, string StressFileLocation)> resolved = await groupLocationResolver.ResolveAsync(group, cancellationToken).ConfigureAwait(false);
                if (!resolved.Success)
                {
                    logger.LogError(
                        "Failed to resolve storage locations for experimental data group '{Identifier}' (StrainStorageEntryId={StrainStorageEntryId}, StressStorageEntryId={StressStorageEntryId}): {Messages}",
                        group.Identifier,
                        group.StrainStorageEntryId,
                        group.StressStorageEntryId,
                        resolved.JoinedMessages);

                    continue;
                }

                strainLocation = resolved.Data.StrainFileLocation;
                stressLocation = resolved.Data.StressFileLocation;
            }

            await semaphoreSlim.WaitAsync(cancellationToken).ConfigureAwait(false);

            string identifier = string.IsNullOrWhiteSpace(group.Identifier) ? Guid.NewGuid().ToString("N") : group.Identifier;
            ExperimentalDataProcessingInput input = MapToInput(request, group, identifier, strainLocation, stressLocation);

            progressNotifier.EnsureChannel(identifier);

            _ = Task.Run(async () =>
            {
                try
                {
                    logger.LogInformation("Starting experimental data pipeline. Input: {@Input}.", input);

                    Result<string> result = await pipeline.ProcessAsync(input).ConfigureAwait(false);
                    if (result.Success)
                    {
                        logger.LogInformation("Experimental data pipeline completed successfully. Input: {@Input}. Result: {@Result}", input, result);
                    }
                    else
                    {
                        logger.LogError("Experimental data pipeline failed. Input: {@Input}. Result: {@Result}", input, result);
                        progressNotifier.TryComplete(identifier);
                    }
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "Experimental data pipeline faulted. Request: {@Request}. Input: {@Input}.", request, input);
                    progressNotifier.TryComplete(identifier, ex);
                }
                finally
                {
                    semaphoreSlim.Release();
                }
            }, CancellationToken.None);

            yield return identifier;
        }
    }

    private static ExperimentalDataProcessingInput MapToInput(
        ExecuteBatchExperimentalDataPipelineRequest request,
        ExperimentalDataGroupRequest group,
        string identifier,
        string strainLocation,
        string stressLocation) => new()
        {
            Identifier = identifier,
            StrainFileLocation = strainLocation,
            StressFileLocation = stressLocation,
            StartExperimentalTimeThreshold = group.StartExperimentalTimeThreshold,
            MechanicalModelName = request.MechanicalModelName,
            TargetSegments = [.. request.TargetSegments.OrderBy(static s => (int)s)],
            CurveFitterType = request.CurveFitterType,
            TargetRSquared = request.TargetRSquared,
            ConfidenceLevel = request.ConfidenceLevel,
            AsymptoteConsecutivePointsThreshold = request.AsymptoteConsecutivePointsThreshold,
            SimulationTimeStep = request.SimulationTimeStep,
            FinalSimulationTime = request.FinalSimulationTime,
            DownsamplingSkipTimeStep = request.DownsamplingSkipTimeStep,
            CoarseTimeStepScales = request.CoarseTimeStepScales,
            Options = request.Options ?? new ExperimentalDataProcessingOptions()
        };
}
