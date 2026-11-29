using MelloSilveiraTools.Core.Files.Models;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.Repositories;

namespace MelloSilveiraTools.MechanicsOfMaterials.Optimizations.ExperimentalData.Commands.Process;

/// <summary>
/// Resolves physical strain and stress file locations for an <see cref="ExperimentalDataGroupRequest"/>
/// from explicit paths or persisted <see cref="StorageEntryMetadataEntity"/> identifiers without exposing
/// physical storage paths to anonymous API callers.
/// </summary>
/// <param name="repository">Relational repository used to resolve storage entry IDs to file locations.</param>
/// <param name="currentUserProvider">Optional current user provider used for defense-in-depth ownership checks.</param>
public sealed class ExperimentalDataGroupLocationResolver(IRepository repository, ICurrentUserProvider currentUserProvider)
{
    /// <summary>
    /// Resolves the physical strain and stress file locations referenced by <paramref name="group"/>.
    /// </summary>
    /// <param name="group">Experimental data group referencing explicit locations or storage entry IDs.</param>
    /// <param name="cancellationToken">Token used to cancel repository queries.</param>
    /// <returns>
    /// A <see cref="Result{T}"/> containing the resolved <c>(StrainFileLocation, StressFileLocation)</c> pair,
    /// or an actionable error result (<c>400</c>, <c>403</c>, or <c>404</c>).
    /// </returns>
    public async Task<Result<(string StrainFileLocation, string StressFileLocation)>> ResolveAsync(ExperimentalDataGroupRequest group, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(group);

        Result<string> strainResult = await ResolveFileLocationAsync(
            group.StrainFileLocation,
            group.StrainStorageEntryId,
            "Strain",
            cancellationToken).ConfigureAwait(false);

        if (!strainResult.Success)
            return Result.CreateError(strainResult.StatusCode, strainResult.JoinedMessages);

        Result<string> stressResult = await ResolveFileLocationAsync(
            group.StressFileLocation,
            group.StressStorageEntryId,
            "Stress",
            cancellationToken).ConfigureAwait(false);

        if (!stressResult.Success)
            return Result.CreateError(stressResult.StatusCode, stressResult.JoinedMessages);

        return Result.CreateSuccessOk((strainResult.Data!, stressResult.Data!));
    }

    private async Task<Result<string>> ResolveFileLocationAsync(
        string? explicitLocation,
        long? storageEntryId,
        string roleLabel,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(explicitLocation))
            return Result.CreateSuccessOk(explicitLocation);

        if (storageEntryId is null or <= 0L)
            return Result.CreateBadRequest($"{roleLabel}FileLocation or a positive {roleLabel}StorageEntryId must be provided.");

        StorageEntryMetadataEntity? entity = await repository
            .GetAsync<StorageEntryMetadataEntity>(storageEntryId.Value, cancellationToken)
            .ConfigureAwait(false);

        if (entity is null)
            return Result.CreateNotFound($"{roleLabel} storage entry metadata with id '{storageEntryId.Value}' was not found.");

        if (currentUserProvider is not null)
        {
            bool isSuperuser = currentUserProvider.IsSuperuser();
            long? currentUserId = currentUserProvider.GetCurrentUserId();
            if (!isSuperuser && entity.UserId is long ownerId && ownerId != currentUserId)
                return Result.CreateForbidden($"You do not have permission to access {roleLabel} storage entry '{storageEntryId.Value}'.");
        }

        if (entity.StorageEntryType == StorageEntryType.Directory || string.IsNullOrWhiteSpace(entity.Location))
            return Result.CreateBadRequest($"{roleLabel} storage entry '{storageEntryId.Value}' does not reference a readable file.");

        return Result.CreateSuccessOk(entity.Location);
    }
}
