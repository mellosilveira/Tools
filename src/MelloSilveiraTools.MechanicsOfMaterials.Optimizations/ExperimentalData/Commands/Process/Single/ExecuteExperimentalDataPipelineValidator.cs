using MelloSilveiraTools.Core.ExtensionMethods;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process.Single;

/// <summary>
/// Validates <see cref="ExecuteExperimentalDataPipelineRequest"/> payloads prior to pipeline execution.
/// </summary>
public sealed class ExecuteExperimentalDataPipelineValidator : ExecuteExperimentalDataPipelineValidatorBase<ExecuteExperimentalDataPipelineRequest>
{
    /// <inheritdoc/>
    protected override void ValidateComplementary(ExecuteExperimentalDataPipelineRequest value, List<string> errors)
        => ValidateGroupRequest(value.ExperimentalDataGroupRequest, groupPrefix: null, errors);
}
