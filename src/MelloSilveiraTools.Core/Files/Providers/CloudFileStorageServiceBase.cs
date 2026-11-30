using MelloSilveiraTools.Core.Files.Models;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.Core.Files.Providers;

/// <summary>
/// Abstract base implementation for cloud object storage providers (such as Azure Blob Storage and AWS S3),
/// consolidating virtual directory prefix construction, canonical key parsing, metadata factory construction,
/// local disk spool initialization, and read-write-delete health probing.
/// </summary>
/// <param name="logger">Logger instance for tracing cloud storage operations and health probes.</param>
/// <param name="timeProvider">The time provider instance used for temporal operations.</param>
/// <param name="basePrefix">Mandatory root virtual prefix configured for the storage container or bucket.</param>
public abstract class CloudFileStorageServiceBase(
    ILogger logger,
    TimeProvider timeProvider,
    string basePrefix)
    : FileStorageServiceBase(timeProvider)
{
    private static readonly char[] CloudPathSeparators = ['/'];
    private readonly string _normalizedBasePrefix = basePrefix.Trim('/');

    /// <inheritdoc />
    public override string ResolveLocation(string identifier, string context, string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);
        return BuildDirectoryPrefix(identifier, context) + fileName;
    }

    /// <inheritdoc />
    public override (string Identifier, string Context, string FileName) ParseLocation(string location)
    {
        if (location.EndsWith('/'))
            throw new FormatException($"Storage location '{location}' does not conform to the canonical layout for provider '{Provider}'.");

        if (!TryStripBasePrefix(location, out string relative))
            throw new FormatException($"Storage location '{location}' does not conform to the canonical layout for provider '{Provider}'.");

        return ParseCanonicalSegments(relative, location, Provider, CloudPathSeparators);
    }

    /// <summary>
    /// Executes an end-to-end health probe performing write (including local spooling and cloud upload),
    /// read with byte-for-byte payload verification, and deletion of a temporary probe object.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><see langword="true"/> when write, read verification, and deletion all succeed; otherwise, <see langword="false"/>.</returns>
    protected async ValueTask<bool> ProbeReadWriteDeleteAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        byte[] expectedPayload = Guid.NewGuid().ToByteArray();
        string probeLocation = ResolveLocation("__health", "probe", $".health-probe-{Guid.NewGuid():N}.tmp");
        bool writeSucceeded = false;
        bool readMatched = false;

        try
        {
            await using (Stream writeStream = await OpenWriteAsync(probeLocation, cancellationToken).ConfigureAwait(false))
            {
                await writeStream.WriteAsync(expectedPayload, cancellationToken).ConfigureAwait(false);
                await writeStream.FlushAsync(cancellationToken).ConfigureAwait(false);
            }

            cancellationToken.ThrowIfCancellationRequested();
            writeSucceeded = true;

            byte[] actualPayload;
            await using (Stream readStream = await OpenReadAsync(probeLocation, cancellationToken).ConfigureAwait(false))
            {
                using MemoryStream buffer = new(expectedPayload.Length);
                await readStream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
                actualPayload = buffer.ToArray();
            }

            readMatched = actualPayload.AsSpan().SequenceEqual(expectedPayload);
        }
        catch
        {
            if (writeSucceeded)
            {
                try
                {
                    await DeleteAsync(probeLocation, CancellationToken.None).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    // Best-effort cleanup so the original write or read failure is preserved.
                    logger.LogWarning(ex, "Failed to delete temporary health probe object '{ProbeLocation}' during cloud storage health check cleanup.", probeLocation);
                }
            }

            throw;
        }

        bool deleted = await DeleteAsync(probeLocation, cancellationToken).ConfigureAwait(false);
        return readMatched && deleted;
    }

    /// <summary>
    /// Builds a standardized forward-slash delimited virtual directory prefix for the active cloud provider,
    /// enforcing non-empty identifier and context segments and applying the configured base prefix.
    /// </summary>
    /// <param name="identifier">The unique identifier.</param>
    /// <param name="context">The contextual domain or category.</param>
    /// <returns>A formatted directory prefix ending with a forward slash.</returns>
    protected string BuildDirectoryPrefix(string identifier, string context)
    {
        ValidatePartition(identifier, context);

        string trimmedIdentifier = identifier.Trim('/');
        string trimmedContext = context.Trim('/');
        ValidatePartition(trimmedIdentifier, trimmedContext);

        return string.IsNullOrEmpty(_normalizedBasePrefix)
            ? $"{trimmedIdentifier}/{trimmedContext}/"
            : $"{_normalizedBasePrefix}/{trimmedIdentifier}/{trimmedContext}/";
    }

    /// <summary>
    /// Extracts the terminal file name segment from a cloud object key, returning <see langword="null"/> for directories or keys ending with a slash.
    /// </summary>
    /// <param name="location">The cloud object key or URI.</param>
    /// <returns>The file name, or <see langword="null"/> when the key represents a directory prefix.</returns>
    protected static string? ExtractFileName(string location)
    {
        if (string.IsNullOrEmpty(location) || location.EndsWith('/'))
            return null;

        int lastSlash = location.LastIndexOf('/');
        string fileName = lastSlash < 0 ? location : location[(lastSlash + 1)..];
        return string.IsNullOrEmpty(fileName) ? null : fileName;
    }

    /// <summary>
    /// Opens an isolated local disk spool write stream via <paramref name="defaultStorage"/> before uploading to the cloud object key.
    /// </summary>
    /// <param name="defaultStorage">Local backing storage service.</param>
    /// <param name="spoolContext">Temporary spool context partition (e.g., <c>"s3-uploads"</c> or <c>"blob-uploads"</c>).</param>
    /// <param name="location">Target cloud object key.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A tuple containing the writable local spool stream and temporary file location.</returns>
    protected static ValueTask<(Stream LocalStream, string TempLocation)> OpenSpoolWriteAsync(
        IFileStorageService defaultStorage,
        string spoolContext,
        string location,
        CancellationToken cancellationToken)
    {
        string fileName = ExtractFileName(location)
            ?? throw new ArgumentException($"Cloud storage location '{location}' must target a file, not a directory prefix.", nameof(location));

        string uploadId = Guid.NewGuid().ToString("N");
        return defaultStorage.CreateWriteAsync(uploadId, spoolContext, fileName, cancellationToken);
    }

    /// <summary>
    /// Creates a <see cref="StorageEntryMetadata"/> snapshot from an enumerated cloud entry whose partition coordinates are already known.
    /// </summary>
    /// <param name="entryType">Whether the entry represents a file or directory.</param>
    /// <param name="location">Cloud object key or virtual prefix.</param>
    /// <param name="identifier">Partition identifier.</param>
    /// <param name="context">Partition domain context.</param>
    /// <param name="sizeBytes">Object payload size in bytes (0 for directories).</param>
    /// <param name="lastModified">Optional remote last-modified timestamp (defaults to UTC now via <see cref="FileStorageServiceBase.TimeProvider"/>).</param>
    /// <returns>A populated <see cref="StorageEntryMetadata"/> instance.</returns>
    protected StorageEntryMetadata CreateCloudEntryMetadata(
        StorageEntryType entryType,
        string location,
        string identifier,
        string context,
        long sizeBytes,
        DateTimeOffset? lastModified = null) => new(
            Provider,
            entryType,
            location,
            identifier,
            context,
            sizeBytes,
            lastModified?.ToUniversalTime() ?? TimeProvider.GetUtcNow(),
            entryType == StorageEntryType.File ? ExtractFileName(location) : null);

    /// <summary>
    /// Creates a <see cref="StorageEntryMetadata"/> snapshot by inferring entry type and partition coordinates from a cloud object key.
    /// </summary>
    /// <param name="location">Cloud object key or virtual prefix.</param>
    /// <param name="sizeBytes">Object payload size in bytes.</param>
    /// <param name="lastModified">Optional remote last-modified timestamp.</param>
    /// <returns>A populated <see cref="StorageEntryMetadata"/> instance.</returns>
    protected StorageEntryMetadata CreateMetadataFromLocation(string location, long sizeBytes, DateTimeOffset? lastModified = null)
    {
        string? fileName = ExtractFileName(location);
        StorageEntryType entryType = fileName is null ? StorageEntryType.Directory : StorageEntryType.File;
        (string identifier, string context) = TryStripBasePrefix(location, out string relative)
            ? ExtractPartitionSegments(relative, entryType, CloudPathSeparators)
            : (string.Empty, string.Empty);

        return new StorageEntryMetadata(
            Provider,
            entryType,
            location,
            identifier,
            context,
            sizeBytes,
            lastModified?.ToUniversalTime() ?? TimeProvider.GetUtcNow(),
            fileName);
    }

    private bool TryStripBasePrefix(string location, out string relative)
    {
        relative = location.Trim('/');
        if (string.IsNullOrEmpty(_normalizedBasePrefix))
            return !string.IsNullOrEmpty(relative);

        string requiredPrefix = $"{_normalizedBasePrefix}/";
        if (!relative.StartsWith(requiredPrefix, StringComparison.Ordinal))
            return false;

        relative = relative[requiredPrefix.Length..];
        return !string.IsNullOrEmpty(relative);
    }
}
