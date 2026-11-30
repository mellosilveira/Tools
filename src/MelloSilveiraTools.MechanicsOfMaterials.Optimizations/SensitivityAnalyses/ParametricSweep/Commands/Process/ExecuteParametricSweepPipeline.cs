using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Pipelines;
using MelloSilveiraTools.Core.Pipelines.Commands;
using MelloSilveiraTools.Core.Pipelines.Notifiers;
using MelloSilveiraTools.Core.Validators;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Pipelines.Models;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.SensitivityAnalyses.ParametricSweep.Commands.Process;

/// <summary>
/// Application command that validates and executes a parametric sweep sensitivity analysis via <see cref="IPipeline{TInput, TOutput}"/>.
/// </summary>
/// <param name="logger">The structured logger instance.</param>
/// <param name="progressNotifier">Pipeline progress notifier whose channel is pre-allocated prior to background scheduling.</param>
/// <param name="pipeline">The parametric sweep pipeline.</param>
/// <param name="validator">Request validator for <see cref="ExecuteParametricSweepPipelineRequest"/>.</param>
public sealed class ExecuteParametricSweepPipeline(
    ILogger<ExecuteParametricSweepPipeline> logger,
    IPipelineProgressNotifier progressNotifier,
    IPipeline<ParametricSweepPipelineInput, string> pipeline,
    IValidator<ExecuteParametricSweepPipelineRequest> validator)
    : ExecutePipeline<ExecuteParametricSweepPipelineRequest, ParametricSweepPipelineInput, string>(logger, progressNotifier, pipeline, validator)
{
    /// <inheritdoc/>
    protected override Task<Result<ParametricSweepPipelineInput>> ResolveInputAsync(ExecuteParametricSweepPipelineRequest request, CancellationToken cancellationToken = default)
    {
        ParametricSweepPipelineInput input = new()
        {
            Identifier = string.IsNullOrWhiteSpace(request.Identifier) ? Guid.NewGuid().ToString("N") : request.Identifier,
            MechanicalModelName = request.MechanicalModelName,
            Baseline = request.Baseline,
            ConstantVariables = request.ConstantVariables,
            ArrayVariables = request.ArrayVariables,
            BaseStrain = request.BaseStrain,
            StrainRange = request.StrainRange,
            RampTimeConsideration = request.RampTimeConsideration,
            RampTime = request.RampTime,
            InitialTime = request.InitialTime,
            TimeStep = request.TimeStep,
            FinalTime = request.FinalTime,
            RootFindingAlgorithm = request.RootFindingAlgorithm,
            BaseRootFindingInput = request.BaseRootFindingInput,
        };

        return Result.CreateSuccessOk(input).ToTask();
    }
}
