using MelloSilveiraTools.Core.Files.Models;

namespace UnitTests.Core.Managers.File;

/// <summary>
/// Unit tests for <see cref="StorageEntryMetadata"/> verifying property resolution,
/// entry type discrimination, file name normalization, required fields, and non-destructive record mutations.
/// </summary>
public sealed class StorageEntryMetadataTests
{
    /// <summary>
    /// Verifies that constructing metadata for a file preserves all properties including the file name.
    /// </summary>
    [Theory]
    [InlineData(@"C:\storage\exp-1\ExperimentalData\data.csv", "data.csv", 1024L)]
    [InlineData("/var/storage/exp-1/ExperimentalData/output.parquet", "output.parquet", 2048L)]
    [InlineData("s3://bucket/exp-1/ExperimentalData/simulation.csv", "simulation.csv", 4096L)]
    public void Constructor_ForFile_PreservesProperties(
        string fullPath,
        string fileName,
        long sizeBytes)
    {
        // Arrange
        DateTimeOffset now = DateTimeOffset.UtcNow;

        // Act
        StorageEntryMetadata metadata = new(
            StorageProvider.Local,
            StorageEntryType.File,
            fullPath,
            "exp-1",
            "ExperimentalData",
            sizeBytes,
            now,
            fileName);

        // Assert
        Assert.Equal(StorageProvider.Local, metadata.StorageProvider);
        Assert.Equal(StorageEntryType.File, metadata.StorageEntryType);
        Assert.Equal(fullPath, metadata.Location);
        Assert.Equal("exp-1", metadata.Identifier);
        Assert.Equal("ExperimentalData", metadata.Context);
        Assert.Equal(sizeBytes, metadata.SizeBytes);
        Assert.Equal(now, metadata.CreatedAt);
        Assert.Equal(fileName, metadata.FileName);
    }

    /// <summary>
    /// Verifies that constructing metadata for a directory or with an empty file name normalizes FileName to null.
    /// </summary>
    [Theory]
    [InlineData(StorageEntryType.Directory, "ignored.csv")]
    [InlineData(StorageEntryType.File, null)]
    [InlineData(StorageEntryType.File, "")]
    public void Constructor_DirectoryOrEmptyFileName_NormalizesFileNameToNull(
        StorageEntryType entryType,
        string? inputFileName)
    {
        // Arrange
        DateTimeOffset now = DateTimeOffset.UtcNow;

        // Act
        StorageEntryMetadata metadata = new(
            StorageProvider.Local,
            entryType,
            @"C:\storage\exp-2\Folders",
            "exp-2",
            "Folders",
            5120L,
            now,
            inputFileName);

        // Assert
        Assert.Equal(entryType, metadata.StorageEntryType);
        Assert.Null(metadata.FileName);
    }

    /// <summary>
    /// Verifies that non-destructive record mutation via 'with' preserves unchanged fields and normalizes modified file names and entry types.
    /// </summary>
    [Fact]
    public void RecordWith_AllowsNonDestructiveMutationAndNormalizesFileName()
    {
        // Arrange
        DateTimeOffset now = DateTimeOffset.UtcNow;
        StorageEntryMetadata metadata = new(
            StorageProvider.Local,
            StorageEntryType.File,
            @"C:\storage\exp-3\ExperimentalData\data.csv",
            "exp-3",
            "ExperimentalData",
            500L,
            now,
            "data.csv");

        // Act - size update
        StorageEntryMetadata sizeUpdated = metadata with { SizeBytes = 1024L };

        // Assert
        Assert.Equal(1024L, sizeUpdated.SizeBytes);
        Assert.Equal(metadata.Location, sizeUpdated.Location);
        Assert.Equal(metadata.FileName, sizeUpdated.FileName);
        Assert.Equal(StorageEntryType.File, sizeUpdated.StorageEntryType);

        // Act - convert to directory via StorageEntryType
        StorageEntryMetadata dirConverted = sizeUpdated with { StorageEntryType = StorageEntryType.Directory };

        // Assert
        Assert.Equal(StorageEntryType.Directory, dirConverted.StorageEntryType);
        Assert.Null(dirConverted.FileName);
        Assert.Equal("exp-3", dirConverted.Identifier);
        Assert.Equal("ExperimentalData", dirConverted.Context);
    }
}
