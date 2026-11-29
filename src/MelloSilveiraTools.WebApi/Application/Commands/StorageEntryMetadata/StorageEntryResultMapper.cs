namespace MelloSilveiraTools.WebApi.Application.Commands.StorageEntryMetadata;

/// <summary>
/// Maps persisted <see cref="Database.RelationalDatabase.Models.Entities.StorageEntryMetadataEntity"/>
/// and <see cref="Core.Files.Models.StorageEntryMetadata"/> snapshots into <see cref="StorageEntryResultData"/> DTOs.
/// </summary>
public sealed class StorageEntryResultMapper
{
    /// <summary>
    /// Builds a <see cref="StorageEntryResultData"/> DTO from the given entity ID, physical storage metadata,
    /// and external correlation identifier, backfilling partition coordinates onto <paramref name="metadata"/>
    /// when a storage provider mock or legacy location omits them.
    /// </summary>
    /// <param name="entityId">Database metadata entity primary key.</param>
    /// <param name="metadata">Physical storage entry metadata snapshot.</param>
    /// <param name="externalIdentifier">External correlation identifier.</param>
    /// <param name="fallbackIdentifier">Optional partition identifier used when <paramref name="metadata"/> has an empty identifier.</param>
    /// <param name="fallbackContext">Optional domain context used when <paramref name="metadata"/> has an empty context.</param>
    /// <returns>The mapped <see cref="StorageEntryResultData"/> record.</returns>
    public StorageEntryResultData Map(
        long entityId,
        Core.Files.Models.StorageEntryMetadata metadata,
        string? externalIdentifier,
        string? fallbackIdentifier = null,
        string? fallbackContext = null)
    {
        ArgumentNullException.ThrowIfNull(metadata);

        string resolvedIdentifier = string.IsNullOrWhiteSpace(metadata.Identifier) && !string.IsNullOrWhiteSpace(fallbackIdentifier)
            ? fallbackIdentifier
            : metadata.Identifier;

        string resolvedContext = string.IsNullOrWhiteSpace(metadata.Context) && !string.IsNullOrWhiteSpace(fallbackContext)
            ? fallbackContext
            : metadata.Context;

        Core.Files.Models.StorageEntryMetadata normalizedMetadata = resolvedIdentifier == metadata.Identifier && resolvedContext == metadata.Context
                ? metadata
                : metadata with { Identifier = resolvedIdentifier, Context = resolvedContext };

        return new StorageEntryResultData(normalizedMetadata, entityId, externalIdentifier);
    }
}
