namespace MelloSilveiraTools.Core.Files.Models;

/// <summary>
/// Immutable snapshot representing persistent storage entry (file or directory) metadata returned by <see cref="Providers.IFileStorageService"/>.
/// Encapsulates the storage provider, entry type, physical location, partition coordinates, size, creation timestamp, and optional file name.
/// </summary>
/// <param name="StorageProvider">The underlying storage provider technology where the entry resides.</param>
/// <param name="StorageEntryType">Indicates whether this entry represents a file or a directory.</param>
/// <param name="Location">The physical path or canonical storage URI.</param>
/// <param name="Identifier">The storage partition identifier (e.g., experiment or analysis identifier).</param>
/// <param name="Context">The storage domain context partition (e.g., <c>ExperimentalData</c>).</param>
/// <param name="SizeBytes">The size in bytes (file size or cumulative directory size).</param>
/// <param name="CreatedAt">UTC timestamp when the entry was created or persisted.</param>
/// <param name="FileName">The file name with extension when <paramref name="StorageEntryType"/> is <see cref="StorageEntryType.File"/>; otherwise, <c>null</c>.</param>
public sealed record StorageEntryMetadata(
    StorageProvider StorageProvider,
    StorageEntryType StorageEntryType,
    string Location,
    string Identifier,
    string Context,
    long SizeBytes,
    DateTimeOffset CreatedAt,
    string? FileName)
{
    private readonly string? _fileName = NormalizeFileName(StorageEntryType, FileName);

    /// <summary>
    /// Gets the file name with extension when <see cref="StorageEntryType"/> is <see cref="StorageEntryType.File"/>; otherwise, <c>null</c>.
    /// </summary>
    public string? FileName
    {
        get => StorageEntryType == StorageEntryType.Directory ? null : _fileName;
        init => _fileName = NormalizeFileName(StorageEntryType, value);
    }
    private static string? NormalizeFileName(StorageEntryType storageEntryType, string? fileName) 
        => storageEntryType == StorageEntryType.Directory || string.IsNullOrEmpty(fileName) ? null : fileName;
}
