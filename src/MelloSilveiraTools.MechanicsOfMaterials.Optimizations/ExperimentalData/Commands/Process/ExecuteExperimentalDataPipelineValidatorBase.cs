using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Validators;
using MelloSilveiraTools.MechanicsOfMaterials.Models.MechanicalModels;
using MelloSilveiraTools.MechanicsOfMaterials.Optimizations.CurveFitting.Models;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process;

/// <summary>
/// Base validator providing common validation logic for experimental data pipeline requests inheriting from <see cref="ExecuteExperimentalDataPipelineRequestBase"/>.
/// </summary>
/// <typeparam name="TRequest">The request type to validate, deriving from <see cref="ExecuteExperimentalDataPipelineRequestBase"/>.</typeparam>
public abstract class ExecuteExperimentalDataPipelineValidatorBase<TRequest> : IValidator<TRequest>
    where TRequest : ExecuteExperimentalDataPipelineRequestBase
{
    /// <inheritdoc/>
    public ValueTask<Result> ValidateAsync(TRequest value, CancellationToken cancellationToken = default)
    {
        if (value is null)
            return ValueTask.FromResult(Result.CreateBadRequest("Experimental data processing request cannot be null."));

        List<string> errors = [];

        errors
            .FluentAddIf(string.IsNullOrWhiteSpace(value.MechanicalModelName), "MechanicalModelName is required.")
            .FluentAddIf(!Enum.IsDefined(value.CurveFitterType), "A valid CurveFitterType must be specified.")
            .FluentAddIf(!double.IsFinite(value.TargetRSquared) || value.TargetRSquared <= 0.0 || value.TargetRSquared > 1.0, "TargetRSquared must be within the interval (0, 1].")
            .FluentAddIf(!double.IsFinite(value.ConfidenceLevel) || value.ConfidenceLevel <= 0.0 || value.ConfidenceLevel >= 1.0, "ConfidenceLevel must be strictly between 0 and 1 (e.g. 0.95 for 95% confidence).")
            .FluentAddIf(value.AsymptoteConsecutivePointsThreshold < 0, "AsymptoteConsecutivePointsThreshold cannot be negative.")
            .FluentAddIf(value.SimulationTimeStep is double simStep && (!double.IsFinite(simStep) || simStep <= 0.0), "SimulationTimeStep must be greater than zero when specified.")
            .FluentAddIf(value.FinalSimulationTime is double finalSim && (!double.IsFinite(finalSim) || finalSim <= 0.0), "FinalSimulationTime must be greater than zero when specified.")
            .FluentAddIf(value.DownsamplingSkipTimeStep is double skipStep && (!double.IsFinite(skipStep) || skipStep < 0.0), "DownsamplingSkipTimeStep cannot be negative.");

        if (value.TargetSegments is null || value.TargetSegments.Count == 0)
        {
            errors.Add("TargetSegments must specify at least one segment type.");
        }
        else
        {
            HashSet<SegmentType> seenSegments = [];
            bool allValid = true;
            foreach (SegmentType segment in value.TargetSegments)
            {
                if (!Enum.IsDefined(segment) || segment is SegmentType.Unknown)
                {
                    errors.Add($"TargetSegments contains an unsupported SegmentType value '{segment}'.");
                    allValid = false;
                    break;
                }

                if (!seenSegments.Add(segment))
                {
                    errors.Add($"TargetSegments contains duplicate SegmentType value '{segment}'.");
                    allValid = false;
                    break;
                }
            }

            bool isQlvModel = string.Equals(value.MechanicalModelName, nameof(MechanicalModel.Fung), StringComparison.Ordinal)
                || string.Equals(value.MechanicalModelName, nameof(MechanicalModel.SimplifiedFung), StringComparison.Ordinal);
            if (allValid && isQlvModel)
            {
                SegmentType[] ordered = [.. seenSegments.OrderBy(static s => (int)s)];
                bool supportedQlv = ordered is [SegmentType.Ramp, SegmentType.Relaxation]
                    or [SegmentType.Ramp, SegmentType.Relaxation, SegmentType.Descent]
                    or [SegmentType.Ramp, SegmentType.Relaxation, SegmentType.Descent, SegmentType.Recovery];

                if (!supportedQlv)
                    errors.Add("TargetSegments for QLV models (Fung and SimplifiedFung) must be [Ramp, Relaxation], [Ramp, Relaxation, Descent], or [Ramp, Relaxation, Descent, Recovery].");
            }
        }

        ValidateComplementary(value, errors);

        Result result = errors.Count == 0 ? Result.CreateSuccessOk() : Result.CreateBadRequest<Result>(errors);
        return ValueTask.FromResult(result);
    }

    /// <summary>
    /// Validates an individual <see cref="ExperimentalDataGroupRequest"/> ensuring that both strain and stress inputs
    /// specify either a non-empty file location or a positive storage entry identifier.
    /// </summary>
    /// <param name="group">Group payload to validate.</param>
    /// <param name="groupPrefix">Optional prefix for batch error messages (e.g. <c>"Group at index 0"</c>).</param>
    /// <param name="errors">Accumulator list of validation error messages.</param>
    protected static void ValidateGroupRequest(ExperimentalDataGroupRequest? group, string? groupPrefix, List<string> errors)
    {
        if (group is null)
        {
            errors.Add(string.IsNullOrWhiteSpace(groupPrefix)
                ? "ExperimentalDataGroupRequest is required."
                : $"{groupPrefix} cannot be null.");
            return;
        }

        ValidateFileSource(group.StrainFileLocation, group.StrainStorageEntryId, "StrainFileLocation", "StrainStorageEntryId", groupPrefix, errors);
        ValidateFileSource(group.StressFileLocation, group.StressStorageEntryId, "StressFileLocation", "StressStorageEntryId", groupPrefix, errors);
    }

    private static void ValidateFileSource(
        string? location,
        long? storageEntryId,
        string locationPropertyName,
        string idPropertyName,
        string? groupPrefix,
        List<string> errors)
    {
        bool hasLocation = !string.IsNullOrWhiteSpace(location);
        bool hasId = storageEntryId.HasValue;

        if (!hasLocation && !hasId)
        {
            errors.Add(string.IsNullOrWhiteSpace(groupPrefix)
                ? $"{locationPropertyName} or {idPropertyName} must be provided."
                : $"{groupPrefix} requires a non-empty {locationPropertyName} or {idPropertyName}.");
            return;
        }

        if (hasId && storageEntryId!.Value <= 0L)
        {
            errors.Add(string.IsNullOrWhiteSpace(groupPrefix)
                ? $"{idPropertyName} must be greater than zero when specified."
                : $"{groupPrefix} requires a positive {idPropertyName} when specified.");
        }
    }

    /// <summary>
    /// Executes complementary validations specific to the concrete request type.
    /// </summary>
    /// <param name="value">The request payload instance being validated.</param>
    /// <param name="errors">Accumulator list of validation error messages.</param>
    protected abstract void ValidateComplementary(TRequest value, List<string> errors);
}
