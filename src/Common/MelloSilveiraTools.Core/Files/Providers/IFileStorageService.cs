using MelloSilveiraTools.Core.Files.Models;

namespace MelloSilveiraTools.Core.Files.Providers;

/// <summary>
/// Storage-agnostic abstraction for file and partition management, location resolution, and stream handling.
/// Enforces the canonical <c>{identifier}/{context}/{fileName}</c> partition layout independent of the
/// underlying storage technology (Local File System, DFS, Azure Blob Storage, Amazon S3).
/// Implementations are registered in dependency injection as keyed services by <see cref="StorageProvider"/>.
/// </summary>
public interface IFileStorageService : IDisposable, IAsyncDisposable
{
    /// <summary>
    /// Gets the storage provider technology managed by this service instance.
    /// </summary>
    StorageProvider Provider { get; }

    /// <summary>
    /// Resolves the canonical storage location or URI for a file within the specified identifier and domain context partition.
    /// </summary>
    /// <param name="identifier">Mandatory unique run, experiment, or analysis identifier.</param>
    /// <param name="context">Mandatory business domain context.</param>
    /// <param name="fileName">Target file name including extension.</param>
    /// <returns>The canonical physical path or storage URI.</returns>
    string ResolveLocation(string identifier, string context, string fileName);

    /// <summary>
    /// Parses a canonical storage location produced by <see cref="ResolveLocation(string, string, string)"/>
    /// back into its <c>(Identifier, Context, FileName)</c> components.
    /// </summary>
    /// <param name="location">Physical path or cloud object key to parse.</param>
    /// <returns>A tuple containing the extracted identifier, domain context, and file name.</returns>
    /// <exception cref="FormatException">Thrown when <paramref name="location"/> does not conform to this provider's canonical layout.</exception>
    (string Identifier, string Context, string FileName) ParseLocation(string location);

    /// <summary>
    /// Asynchronously opens a stream for writing to the specified physical path or storage URI.
    /// </summary>
    /// <param name="location">Physical path or storage URI.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A writable <see cref="Stream"/>.</returns>
    ValueTask<Stream> OpenWriteAsync(string location, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously creates or overwrites a file at the contextually resolved location and opens a stream for writing, returning both stream and canonical location.
    /// </summary>
    /// <param name="identifier">Mandatory unique run, experiment, or analysis identifier.</param>
    /// <param name="context">Mandatory business domain context.</param>
    /// <param name="fileName">Target file name including extension.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A tuple containing the writable <see cref="Stream"/> and the canonical storage location.</returns>
    ValueTask<(Stream Stream, string Location)> CreateWriteAsync(string identifier, string context, string fileName, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously creates a timestamped file at the contextually resolved location and opens a stream for writing, returning both stream and canonical location.
    /// </summary>
    /// <param name="identifier">Mandatory unique run, experiment, or analysis identifier.</param>
    /// <param name="context">Mandatory business domain context.</param>
    /// <param name="filePrefix">Business identifier prefix.</param>
    /// <param name="fileExtension">File extension including dot (e.g., ".csv").</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A tuple containing the writable <see cref="Stream"/> and the canonical storage location.</returns>
    ValueTask<(Stream Stream, string Location)> CreateWriteTimebasedAsync(string identifier, string context, string filePrefix, string fileExtension, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously creates a timestamped file at the contextually resolved location and opens a stream for writing, returning both stream and canonical location.
    /// </summary>
    /// <param name="identifier">Mandatory unique run, experiment, or analysis identifier.</param>
    /// <param name="context">Mandatory business domain context.</param>
    /// <param name="fileExtension">File extension including dot (e.g., ".csv").</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A tuple containing the writable <see cref="Stream"/> and the canonical storage location.</returns>
    ValueTask<(Stream Stream, string Location)> CreateWriteTimebasedAsync(string identifier, string context, string fileExtension, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously opens a stream for reading from the specified physical path or storage URI.
    /// </summary>
    /// <param name="location">Physical path or storage URI.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A readable <see cref="Stream"/>.</returns>
    ValueTask<Stream> OpenReadAsync(string location, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously checks whether the file or directory exists at the specified physical path or storage URI.
    /// </summary>
    /// <param name="location">Physical path or storage URI.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><see langword="true"/> if the entry exists; otherwise, <see langword="false"/>.</returns>
    ValueTask<bool> ExistsAsync(string location, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously retrieves storage entry metadata for a specific physical path or storage URI.
    /// </summary>
    /// <param name="location">Physical path or storage URI.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A populated <see cref="StorageEntryMetadata"/> instance.</returns>
    ValueTask<StorageEntryMetadata> GetMetadataAsync(string location, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously deletes the file or directory at the specified physical path or storage URI if it exists.
    /// </summary>
    /// <param name="location">Physical path or storage URI.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><see langword="true"/> if the entry was deleted; otherwise, <see langword="false"/>.</returns>
    ValueTask<bool> DeleteAsync(string location, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously lists storage entries within the specified <paramref name="identifier"/> and <paramref name="context"/> partition,
    /// optionally filtered to only files or directories via <paramref name="entryType"/>.
    /// </summary>
    /// <param name="identifier">Mandatory unique run, experiment, or analysis identifier.</param>
    /// <param name="context">Mandatory business domain context.</param>
    /// <param name="entryType">Optional entry type filter; <see langword="null"/> returns both files and directories.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>An asynchronous stream of <see cref="StorageEntryMetadata"/> items.</returns>
    IAsyncEnumerable<StorageEntryMetadata> ListEntriesAsync(string identifier, string context, StorageEntryType? entryType = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously moves a file from <paramref name="sourceLocation"/> to <paramref name="destinationLocation"/>.
    /// </summary>
    /// <param name="sourceLocation">Current physical path or storage URI of the source file.</param>
    /// <param name="destinationLocation">Target physical path or storage URI.</param>
    /// <param name="overwrite">When <see langword="true"/>, replaces any existing destination file; when <see langword="false"/>, throws <see cref="IOException"/> if the destination already exists.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <exception cref="IOException">Thrown when <paramref name="overwrite"/> is <see langword="false"/> and <paramref name="destinationLocation"/> already exists.</exception>
    ValueTask MoveAsync(string sourceLocation, string destinationLocation, bool overwrite = true, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously computes the lowercase hexadecimal SHA-256 digest of the file at <paramref name="location"/>.
    /// </summary>
    /// <param name="location">Physical path or storage URI.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The lowercase hexadecimal SHA-256 hash string.</returns>
    ValueTask<string> ComputeSha256Async(string location, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously streams <paramref name="sourceStream"/> into the contextually resolved location while computing
    /// its lowercase hexadecimal SHA-256 digest and written byte count in a single pass.
    /// </summary>
    /// <param name="identifier">Mandatory unique run, experiment, or analysis identifier.</param>
    /// <param name="context">Mandatory business domain context.</param>
    /// <param name="fileName">Target file name including extension.</param>
    /// <param name="sourceStream">Readable source stream to persist.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A tuple containing the resolved storage location, lowercase SHA-256 hash, and total written bytes.</returns>
    ValueTask<(string Location, string Sha256Hash, long SizeBytes)> WriteAndHashAsync(string identifier, string context, string fileName, Stream sourceStream, CancellationToken cancellationToken = default);

    /// <summary>
    /// Asynchronously verifies that the underlying storage infrastructure (directory/mount, container, or bucket)
    /// is reachable and supports write, read, and delete operations.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><see langword="true"/> when the storage provider is healthy and all probe operations succeeded; otherwise, <see langword="false"/>.</returns>
    ValueTask<bool> IsHealthAsync(CancellationToken cancellationToken = default);
}
