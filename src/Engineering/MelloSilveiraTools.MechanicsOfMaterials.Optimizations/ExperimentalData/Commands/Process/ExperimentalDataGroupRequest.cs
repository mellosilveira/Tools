namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process;

/// <summary>
/// Represents an individual experimental data group (<c>strain.csv</c> and <c>stress.csv</c> pair) within a pipeline execution request.
/// Each file may be identified either by its storage location (authenticated callers) or by its persisted storage entry ID
/// (<see cref="StrainStorageEntryId"/> / <see cref="StressStorageEntryId"/>) when physical paths are redacted for anonymous callers.
/// </summary>
public record ExperimentalDataGroupRequest
{
    /// <summary>
    /// Optional predefined analysis identifier. If not provided, a unique GUID-based identifier is generated.
    /// </summary>
    public string? Identifier { get; init; }

    /// <summary>
    /// Optional threshold time to ignore initial transient data for this specific group.
    /// </summary>
    public double? StartExperimentalTimeThreshold { get; init; }

    /// <summary>
    /// Optional storage location URI or path for the raw experimental strain time-history CSV.
    /// Required when <see cref="StrainStorageEntryId"/> is omitted.
    /// </summary>
    public string? StrainFileLocation { get; init; }

    /// <summary>
    /// Optional storage location URI or path for the raw experimental stress time-history CSV.
    /// Required when <see cref="StressStorageEntryId"/> is omitted.
    /// </summary>
    public string? StressFileLocation { get; init; }

    /// <summary>
    /// Optional persisted storage metadata entity ID for the raw experimental strain time-history CSV.
    /// Required when <see cref="StrainFileLocation"/> is omitted (e.g., anonymous callers).
    /// </summary>
    public long? StrainStorageEntryId { get; init; }

    /// <summary>
    /// Optional persisted storage metadata entity ID for the raw experimental stress time-history CSV.
    /// Required when <see cref="StressFileLocation"/> is omitted (e.g., anonymous callers).
    /// </summary>
    public long? StressStorageEntryId { get; init; }
}
