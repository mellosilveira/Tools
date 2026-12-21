using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.WebApi.Application.Commands.Crud.Read;
using MelloSilveiraTools.WebApi.Application.Commands.Crud.Update;
using MelloSilveiraTools.WebApi.Application.Endpoints;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace MelloSilveiraTools.Legal.Endpoints;

/// <summary>
/// Shared minimal-API mapping helpers for <c>MelloSilveiraTools.Legal</c> CRUD groups supporting
/// authorization policies, soft deletion, and optional custom joined <c>GET /</c> projections.
/// </summary>
public static class LegalEndpointRouteExtensions
{
    /// <summary>
    /// Maps standard authenticated CRUD endpoints (add, get by id, paged list, update, delete, stream)
    /// for a non-soft-deletable legal entity.
    /// </summary>
    public static RouteGroupBuilder MapLegalCrud<TEntity, TFilter>(
        this IEndpointRouteBuilder builder,
        string pattern,
        string resourceName,
        string tag,
        string readPolicy,
        string writePolicy,
        bool mapPagedGet = true)
        where TEntity : EntityBase, new()
        where TFilter : FilterBase, new()
    {
        RouteGroupBuilder group = builder.MapGroup(pattern).WithTags(tag);

        group.MapAdd<TEntity>("/", resourceName).RequireAuthorization(writePolicy);

        group
            .MapGet("/{id:long}", async (HttpContext httpContext, [FromServices] ReadEntityById<TEntity> operation, long id) => await operation
                .ExecuteAsync(new ReadEntityByIdRequest { Id = id, ResourceName = resourceName }, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(readPolicy)
            .Produces<Result<TEntity>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName($"LegalReadById_{SanitizeName(resourceName)}")
            .WithSummary($"Retrieves a single {resourceName} by identifier.");

        if (mapPagedGet)
        {
            group
                .MapGet("/", async (HttpContext httpContext, [FromServices] ReadEntityPaged<TEntity, TFilter> operation,
                    [AsParameters] TFilter filter, [AsParameters] Pagination pagination) => await operation
                    .ExecuteAsync(new ReadEntityPagedRequest<TFilter>
                    {
                        Filter = filter,
                        Pagination = pagination,
                        ResourceName = resourceName
                    }, httpContext.RequestAborted)
                    .ToHttpResultAsync()
                    .ConfigureAwait(false))
                .RequireAuthorization(readPolicy)
                .Produces<PagedResult<TEntity>>(StatusCodes.Status200OK)
                .WithName($"LegalReadPaged_{SanitizeName(resourceName)}")
                .WithSummary($"Retrieves a paginated list of {resourceName}.");
        }

        group
            .MapPut("/{id:long}", async (HttpContext httpContext, [FromServices] UpdateEntity<TEntity> operation, long id, [FromBody] TEntity entity) => await operation
                .ExecuteAsync(new UpdateEntityRequest<TEntity> { Id = id, Entity = entity, ResourceName = resourceName }, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(writePolicy)
            .Produces<Result>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status204NoContent)
            .WithName($"LegalUpdate_{SanitizeName(resourceName)}")
            .WithSummary($"Updates an existing {resourceName}.");

        group
            .MapDelete("/{id:long}", async (HttpContext httpContext, [FromServices] IRepository repository, long id) =>
            {
                await repository.DeleteAsync<TEntity>(id, httpContext.RequestAborted).ConfigureAwait(false);
                Result result = Result.CreateSuccessOk();
                return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);
            })
            .RequireAuthorization(writePolicy)
            .Produces<Result>(StatusCodes.Status200OK)
            .WithName($"LegalDelete_{SanitizeName(resourceName)}")
            .WithSummary($"Deletes a {resourceName} by identifier.");

        group.MapStream<TEntity, TFilter>("/stream", resourceName).RequireAuthorization(readPolicy);

        return group;
    }

    /// <summary>
    /// Maps CRUD endpoints for a soft-deletable legal entity where <c>DELETE /{id}</c> sets
    /// <c>is_deleted = TRUE</c> and <c>deleted_at = now</c> instead of issuing a physical <c>DELETE</c>.
    /// </summary>
    public static RouteGroupBuilder MapLegalSoftDeleteCrud<TEntity, TFilter>(
        this IEndpointRouteBuilder builder,
        string pattern,
        string resourceName,
        string tag,
        string readPolicy,
        string writePolicy,
        bool mapPagedGet = true)
        where TEntity : SoftDeletableCompanyScopedEntityBase, new()
        where TFilter : FilterBase, new()
    {
        RouteGroupBuilder group = builder.MapGroup(pattern).WithTags(tag);

        group.MapAdd<TEntity>("/", resourceName).RequireAuthorization(writePolicy);

        group
            .MapGet("/{id:long}", async (HttpContext httpContext, [FromServices] ReadEntityById<TEntity> operation, long id) => await operation
                .ExecuteAsync(new ReadEntityByIdRequest { Id = id, ResourceName = resourceName }, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(readPolicy)
            .Produces<Result<TEntity>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName($"LegalReadById_{SanitizeName(resourceName)}")
            .WithSummary($"Retrieves a single {resourceName} by identifier.");

        if (mapPagedGet)
        {
            group
                .MapGet("/", async (HttpContext httpContext, [FromServices] ReadEntityPaged<TEntity, TFilter> operation,
                    [AsParameters] TFilter filter, [AsParameters] Pagination pagination) => await operation
                    .ExecuteAsync(new ReadEntityPagedRequest<TFilter>
                    {
                        Filter = filter,
                        Pagination = pagination,
                        ResourceName = resourceName
                    }, httpContext.RequestAborted)
                    .ToHttpResultAsync()
                    .ConfigureAwait(false))
                .RequireAuthorization(readPolicy)
                .Produces<PagedResult<TEntity>>(StatusCodes.Status200OK)
                .WithName($"LegalReadPaged_{SanitizeName(resourceName)}")
                .WithSummary($"Retrieves a paginated list of {resourceName}.");
        }

        group
            .MapPut("/{id:long}", async (HttpContext httpContext, [FromServices] UpdateEntity<TEntity> operation, long id, [FromBody] TEntity entity) => await operation
                .ExecuteAsync(new UpdateEntityRequest<TEntity> { Id = id, Entity = entity, ResourceName = resourceName }, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(writePolicy)
            .Produces<Result>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status204NoContent)
            .WithName($"LegalUpdate_{SanitizeName(resourceName)}")
            .WithSummary($"Updates an existing {resourceName}.");

        group
            .MapDelete("/{id:long}", async (
                HttpContext httpContext,
                [FromServices] IRepository repository,
                [FromServices] TimeProvider timeProvider,
                long id) =>
            {
                TEntity? existing = await repository.GetAsync<TEntity>(id, httpContext.RequestAborted).ConfigureAwait(false);
                if (existing is null)
                    return await Task.FromResult<Result>(Result.CreateNotFound($"{resourceName} '{id}' was not found.")).ToHttpResultAsync().ConfigureAwait(false);

                if (existing.IsDeleted)
                    return await Task.FromResult(Result.CreateSuccessOk()).ToHttpResultAsync().ConfigureAwait(false);

                existing.IsDeleted = true;
                existing.DeletedAt = timeProvider.GetUtcNow();
                bool updated = await repository.TryUpdateAsync(existing, httpContext.RequestAborted).ConfigureAwait(false);
                Result response = updated
                    ? Result.CreateSuccessOk()
                    : Result.CreateNotFound($"{resourceName} '{id}' was not found.");
                return await Task.FromResult(response).ToHttpResultAsync().ConfigureAwait(false);
            })
            .RequireAuthorization(writePolicy)
            .Produces<Result>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName($"LegalSoftDelete_{SanitizeName(resourceName)}")
            .WithSummary($"Soft-deletes a {resourceName} by marking is_deleted = TRUE and deleted_at = UTC now.");

        group.MapStream<TEntity, TFilter>("/stream", resourceName).RequireAuthorization(readPolicy);

        return group;
    }

    private static string SanitizeName(string value)
        => value.Replace(' ', '_').Replace('-', '_');
}
