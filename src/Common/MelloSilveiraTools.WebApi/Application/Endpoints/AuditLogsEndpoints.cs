using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.WebApi.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace MelloSilveiraTools.WebApi.Application.Endpoints;

/// <summary>
/// Maps paginated, filterable domain audit log query endpoints under <c>/api/v1/audit-logs</c>.
/// Restricted to <see cref="AuthorizationPolicies.CompanyAdmin"/>.
/// </summary>
public static class AuditLogsEndpoints
{
    /// <summary>
    /// Maps <c>GET /</c> under <paramref name="pattern"/>.
    /// </summary>
    /// <param name="builder">Endpoint route builder.</param>
    /// <param name="pattern">Route prefix; defaults to <c>"/api/v1/audit-logs"</c>.</param>
    /// <returns>The created <see cref="RouteGroupBuilder"/>.</returns>
    public static RouteGroupBuilder MapAuditLogsEndpoints(
        this IEndpointRouteBuilder builder,
        string pattern = "/api/v1/audit-logs")
    {
        RouteGroupBuilder group = builder.MapGroup(pattern).WithTags("AuditLogs");

        group.MapGet("/", async (
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository,
            [FromQuery] string? entityName = null,
            [FromQuery] string? action = null,
            [FromQuery] long? userId = null,
            [FromQuery] DateTimeOffset? from = null,
            [FromQuery] DateTimeOffset? to = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50) =>
        {
            long? companyId = currentUserProvider.GetCurrentCompanyId();
            bool isSuperuser = currentUserProvider.IsSuperuser();
            if (companyId is null && !isSuperuser)
                return Result.CreateBadRequest("Active company context is required.").ToHttpResult();

            int safePage = Math.Max(1, page);
            int safePageSize = Math.Clamp(pageSize, 1, 200);

            AuditLogFilter filter = new()
            {
                CompanyId = companyId,
                EntityName = string.IsNullOrWhiteSpace(entityName) ? null : entityName.Trim(),
                Action = string.IsNullOrWhiteSpace(action) ? null : action.Trim(),
                UserId = userId,
                From = from,
                To = to
            };

            Pagination pagination = new()
            {
                SortOrder = SortOrder.Desc,
                Limit = safePageSize,
                Offset = (safePage - 1) * safePageSize
            };

            List<AuditLogEntity> items = [];
            await foreach (AuditLogEntity entry in repository.GetAsync<AuditLogEntity, AuditLogFilter>(
                filter,
                pagination: pagination,
                cancellationToken: httpContext.RequestAborted))
            {
                items.Add(entry);
            }

            long totalCount = await repository.CountAsync<AuditLogEntity, AuditLogFilter>(filter, httpContext.RequestAborted).ConfigureAwait(false);
            PagedResult<AuditLogEntity> paged = new()
            {
                Success = true,
                StatusCode = StatusCode.OK,
                Data = items,
                TotalCount = totalCount,
                PageNumber = safePage,
                PageSize = safePageSize
            };

            return paged.ToHttpResult();
        })
        .RequireAuthorization(AuthorizationPolicies.CompanyAdmin)
        .Produces<PagedResult<AuditLogEntity>>(StatusCodes.Status200OK)
        .WithName("AuditLogsList")
        .WithSummary("Lists paginated audit logs scoped to the active company (admin/socio/superuser only).");

        return group;
    }
}
