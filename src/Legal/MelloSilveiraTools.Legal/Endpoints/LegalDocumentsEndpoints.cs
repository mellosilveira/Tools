using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Files.Providers;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Providers;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.Legal.Entities;
using MelloSilveiraTools.Legal.Filters;
using MelloSilveiraTools.Legal.Models;
using MelloSilveiraTools.Legal.Services;
using MelloSilveiraTools.WebApi.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace MelloSilveiraTools.Legal.Endpoints;

/// <summary>
/// Maps document templates, CLM contracts, vaulted documents (with signed short-lived downloads),
/// document comments, and document request endpoints under <c>/api/v1/legal/...</c>.
/// </summary>
public static class LegalDocumentsEndpoints
{
    /// <summary>
    /// Maps all document and contract endpoints for <c>MelloSilveiraTools.Legal</c>.
    /// </summary>
    /// <param name="builder">Endpoint route builder receiving the routes.</param>
    /// <returns>The same <paramref name="builder"/> instance to allow chaining.</returns>
    public static IEndpointRouteBuilder MapLegalDocumentsEndpoints(this IEndpointRouteBuilder builder)
    {
        builder.MapLegalCrud<DocumentTemplateEntity, DocumentTemplateFilter>(
            "/api/v1/legal/document-templates",
            "document template",
            "Legal - Documents",
            AuthorizationPolicies.CompanyStaff,
            AuthorizationPolicies.CompanyStaff);

        builder.MapLegalSoftDeleteCrud<ContractDocumentEntity, ContractDocumentFilter>(
            "/api/v1/legal/contracts",
            "contract document",
            "Legal - Contracts",
            AuthorizationPolicies.CompanyMember,
            AuthorizationPolicies.CompanyStaff);

        RouteGroupBuilder documentsGroup = builder.MapLegalSoftDeleteCrud<DocumentEntity, DocumentFilter>(
            "/api/v1/legal/documents",
            "legal document",
            "Legal - Documents",
            AuthorizationPolicies.CompanyMember,
            AuthorizationPolicies.CompanyMember,
            mapPagedGet: false);

        documentsGroup
            .MapGet("/", async (
                HttpContext httpContext,
                [FromServices] ILegalQueryService queryService,
                string? category,
                long? clientId,
                long? caseId,
                string? search,
                bool? includeDeleted,
                [AsParameters] Pagination pagination) => await queryService
                .GetDocumentsAsync(category, clientId, caseId, search, includeDeleted ?? false, pagination, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyMember)
            .Produces<PagedResult<DocumentReadDto>>(StatusCodes.Status200OK)
            .WithName("LegalReadPaged_DocumentsJoined")
            .WithSummary("Retrieves a paginated list of vaulted documents joined with client name and case title.");

        documentsGroup
            .MapGet("/{id:long}/download-url", async (
                HttpContext httpContext,
                [FromServices] IRepository repository,
                [FromServices] ICurrentUserProvider currentUserProvider,
                [FromServices] IDocumentDownloadTokenService tokenService,
                long id) =>
            {
                long? companyId = currentUserProvider.GetCurrentCompanyId();
                long? userId = currentUserProvider.GetCurrentUserId();
                if (!companyId.HasValue || !userId.HasValue)
                    return await Task.FromResult<Result>(Result.CreateUnauthorized("Active user and company context are required.")).ToHttpResultAsync().ConfigureAwait(false);

                DocumentEntity? document = await repository.GetAsync<DocumentEntity>(id, httpContext.RequestAborted).ConfigureAwait(false);
                if (document is null || document.IsDeleted)
                    return await Task.FromResult<Result>(Result.CreateNotFound($"Document '{id}' was not found.")).ToHttpResultAsync().ConfigureAwait(false);

                string? role = currentUserProvider.GetCurrentCompanyRole();
                bool isClientPortal = string.Equals(role, MembershipRoles.Cliente, StringComparison.OrdinalIgnoreCase);
                if (isClientPortal && !document.VisibleInPortal)
                    return await Task.FromResult<Result>(Result.CreateForbidden("Document is not visible in the client portal.")).ToHttpResultAsync().ConfigureAwait(false);

                (string token, DateTimeOffset expiresAtUtc) = tokenService.CreateToken(document.CompanyId, document.Id, userId.Value);
                string url = $"/api/v1/legal/documents/download?token={Uri.EscapeDataString(token)}";
                Result<DocumentDownloadUrlResponse> response = Result.CreateSuccessOk(
                    new DocumentDownloadUrlResponse(document.Id, url, expiresAtUtc, document.FileName));
                return await Task.FromResult(response).ToHttpResultAsync().ConfigureAwait(false);
            })
            .RequireAuthorization(AuthorizationPolicies.CompanyMember)
            .Produces<Result<DocumentDownloadUrlResponse>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status403Forbidden)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName("LegalDocumentDownloadUrl")
            .WithSummary("Generates a short-lived HMAC-SHA256 signed URL for downloading a vaulted document.");

        documentsGroup
            .MapGet("/download", async (
                HttpContext httpContext,
                [FromServices] IDocumentDownloadTokenService tokenService,
                [FromServices] IRepository repository,
                [FromServices] ICurrentUserProvider currentUserProvider,
                [FromServices] ServiceLocator serviceLocator,
                [FromQuery] string? token) =>
            {
                bool valid = tokenService.TryValidateToken(token, out DocumentDownloadTokenPayload payload);
                if (!valid)
                    return Results.Unauthorized();

                // Re-resolve live membership role so ClientPortal RLS restrictions remain enforced even on signed URL access.
                using IDisposable lookupScope = currentUserProvider.BeginScope(payload.UserId, isSuperuser: false, payload.CompanyId, null);
                UserEntity? user = await repository.GetAsync<UserEntity>(payload.UserId, httpContext.RequestAborted).ConfigureAwait(false);
                if (user is null || !user.IsActive)
                    return Results.Unauthorized();

                CompanyMembershipEntity? membership = await repository
                    .GetFirstOrDefaultAsync<CompanyMembershipEntity, CompanyMembershipFilter>(
                        new CompanyMembershipFilter
                        {
                            CompanyId = payload.CompanyId,
                            UserId = payload.UserId,
                            IsActive = true,
                            Status = MembershipStatuses.Active
                        },
                        cancellationToken: httpContext.RequestAborted)
                    .ConfigureAwait(false);

                if (!user.IsSuperuser && membership is null)
                    return Results.Forbid();

                using IDisposable documentScope = currentUserProvider.BeginScope(user.Id, user.IsSuperuser, payload.CompanyId, membership?.Role);
                DocumentEntity? document = await repository.GetAsync<DocumentEntity>(payload.DocumentId, httpContext.RequestAborted).ConfigureAwait(false);
                if (document is null || document.IsDeleted)
                    return Results.NotFound();

                bool isClientPortal = !user.IsSuperuser && string.Equals(membership?.Role, MembershipRoles.Cliente, StringComparison.OrdinalIgnoreCase);
                if (isClientPortal && !document.VisibleInPortal)
                    return Results.Forbid();

                if (!document.StorageEntryId.HasValue || document.StorageEntryId.Value <= 0)
                    return Results.NotFound();

                StorageEntryMetadataEntity? storageEntry = await repository
                    .GetAsync<StorageEntryMetadataEntity>(document.StorageEntryId.Value, httpContext.RequestAborted)
                    .ConfigureAwait(false);
                if (storageEntry is null)
                    return Results.NotFound();

                IFileStorageService? fileStorageService = serviceLocator.GetKeyedService<IFileStorageService>(storageEntry.StorageProvider);
                if (fileStorageService is null)
                    return Results.NotFound();

                bool exists = await fileStorageService.ExistsAsync(storageEntry.Location, httpContext.RequestAborted).ConfigureAwait(false);
                if (!exists)
                    return Results.NotFound();

                Stream stream = await fileStorageService.OpenReadAsync(storageEntry.Location, httpContext.RequestAborted).ConfigureAwait(false);
                string fileName = !string.IsNullOrWhiteSpace(document.FileName)
                    ? document.FileName
                    : storageEntry.FileName ?? $"document-{document.Id}";
                string contentType = !string.IsNullOrWhiteSpace(storageEntry.ContentType)
                    ? storageEntry.ContentType
                    : "application/octet-stream";

                return Results.Stream(stream, contentType: contentType, fileDownloadName: fileName, enableRangeProcessing: true);
            })
            .AllowAnonymous()
            .WithName("LegalDocumentDownloadByToken")
            .WithSummary("Streams a vaulted document using a validated short-lived HMAC-SHA256 signed download token.");

        builder.MapLegalCrud<DocumentCommentEntity, DocumentCommentFilter>(
            "/api/v1/legal/document-comments",
            "document comment",
            "Legal - Documents",
            AuthorizationPolicies.CompanyStaff,
            AuthorizationPolicies.CompanyStaff);

        builder.MapLegalCrud<DocumentRequestEntity, DocumentRequestFilter>(
            "/api/v1/legal/document-requests",
            "document request",
            "Legal - Documents",
            AuthorizationPolicies.CompanyMember,
            AuthorizationPolicies.CompanyMember);

        return builder;
    }
}
