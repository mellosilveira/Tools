using MelloSilveiraTools.Core.Files.Models;
using MelloSilveiraTools.Core.Security;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace MelloSilveiraTools.WebApi.Application.Serializers;

/// <summary>
/// Wraps an <see cref="IJsonTypeInfoResolver"/> so <see cref="StorageEntryMetadata.Location"/> is serialized
/// only when an authenticated user context (<see cref="ICurrentUserProvider.GetCurrentUserId"/> non-null) is active.
/// Anonymous requests omit <c>location</c> from serialized JSON payloads while keeping <see cref="StorageEntryMetadata"/> intact.
/// </summary>
/// <param name="innerResolver">Underlying JSON type-info resolver to delegate contract creation to.</param>
/// <param name="currentUserProvider">Provider resolving the current authenticated user identifier, if any.</param>
internal sealed class AnonymousStorageLocationJsonTypeInfoResolver(
    IJsonTypeInfoResolver innerResolver,
    ICurrentUserProvider currentUserProvider)
    : IJsonTypeInfoResolver
{
    /// <inheritdoc/>
    public JsonTypeInfo? GetTypeInfo(Type type, JsonSerializerOptions options)
    {
        JsonTypeInfo? typeInfo = innerResolver.GetTypeInfo(type, options);
        if (typeInfo is null || type != typeof(StorageEntryMetadata) || typeInfo.Kind != JsonTypeInfoKind.Object)
            return typeInfo;

        foreach (JsonPropertyInfo property in typeInfo.Properties)
        {
            if (!string.Equals(property.Name, nameof(StorageEntryMetadata.Location), StringComparison.OrdinalIgnoreCase))
                continue;

            Func<object, object?, bool>? previousShouldSerialize = property.ShouldSerialize;
            property.ShouldSerialize = (parent, value) =>
            {
                long? userId = currentUserProvider.GetCurrentUserId();
                return userId is not null && (previousShouldSerialize is null || previousShouldSerialize(parent, value));
            };
        }

        return typeInfo;
    }
}
