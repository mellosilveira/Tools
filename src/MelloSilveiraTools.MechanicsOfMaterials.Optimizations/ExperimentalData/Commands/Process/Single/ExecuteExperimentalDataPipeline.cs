using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Pipelines;
using MelloSilveiraTools.Core.Pipelines.Commands;
using MelloSilveiraTools.Core.Pipelines.Notifiers;
using MelloSilveiraTools.Core.Validators;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Pipelines.Models;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process.Single;

/// <summary>
/// Executes the experimental data processing pipeline for a single pair of stress and strain files.
/// </summary>
public class ExecuteExperimentalDataPipeline(
    ILogger<ExecuteExperimentalDataPipeline> logger,
    IPipelineProgressNotifier progressNotifier,
    IPipeline<ExperimentalDataProcessingInput, string> pipeline,
    IValidator<ExecuteExperimentalDataPipelineRequest> validator,
    ExperimentalDataGroupLocationResolver groupLocationResolver)
    : ExecutePipeline<ExecuteExperimentalDataPipelineRequest, ExperimentalDataProcessingInput, string>(logger, progressNotifier, pipeline, validator)
{
    /// <inheritdoc/>
    protected override async Task<Result<ExperimentalDataProcessingInput>> ResolveInputAsync(
        ExecuteExperimentalDataPipelineRequest request,
        CancellationToken cancellationToken = default)
    {
        ExperimentalDataGroupRequest group = request.ExperimentalDataGroupRequest;
        if (!string.IsNullOrWhiteSpace(group.StrainFileLocation) && !string.IsNullOrWhiteSpace(group.StressFileLocation))
            return Result.CreateSuccessOk(MapToInput(request, group.StrainFileLocation, group.StressFileLocation));

        Result<(string StrainFileLocation, string StressFileLocation)> resolved = await groupLocationResolver.ResolveAsync(group, cancellationToken).ConfigureAwait(false);
        if (!resolved.Success)
            return Result.CreateError(resolved.StatusCode, resolved.JoinedMessages);

        return Result.CreateSuccessOk(MapToInput(request, resolved.Data.StrainFileLocation, resolved.Data.StressFileLocation));
    }

    private static ExperimentalDataProcessingInput MapToInput(ExecuteExperimentalDataPipelineRequest request, string strainFileLocation, string stressFileLocation) => new()
    {
        Identifier = string.IsNullOrWhiteSpace(request.ExperimentalDataGroupRequest.Identifier) ? Guid.NewGuid().ToString("N") : request.ExperimentalDataGroupRequest.Identifier,
        StrainFileLocation = strainFileLocation,
        StressFileLocation = stressFileLocation,
        StartExperimentalTimeThreshold = request.ExperimentalDataGroupRequest.StartExperimentalTimeThreshold,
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
        // TODO: In next versions, analyze if it must be a settings.
        Options = request.Options ?? new ExperimentalDataProcessingOptions()
    };
}
