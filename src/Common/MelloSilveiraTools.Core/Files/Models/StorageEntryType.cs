namespace MelloSilveiraTools.Core.Files.Models;

/// <summary>
/// Identifies whether a storage entry represents a file or a directory.
/// </summary>
public enum StorageEntryType
{
    /// <summary>
    /// A stored file entry with binary or text content.
    /// </summary>
    File = 0,

    /// <summary>
    /// A directory or virtual key prefix container.
    /// </summary>
    Directory = 1
}
