namespace MelloSilveiraTools.WebApi.Application.Commands.StorageEntryMetadata;

/// <summary>
/// API response payload pairing a persisted metadata entity ID with its physical storage metadata
/// and external correlation identifier.
/// </summary>
/// <param name="Metadata">Physical storage entry metadata snapshot including partition <c>Identifier</c> and <c>Context</c>.</param>
/// <param name="EntityId">Database primary key of the <c>storage_entry_metadata</c> record.</param>
/// <param name="ExternalIdentifier">External correlation identifier linking the file to an experiment or run.</param>
public record StorageEntryResultData(
    Core.Files.Models.StorageEntryMetadata Metadata,
    long EntityId,
    string? ExternalIdentifier);
