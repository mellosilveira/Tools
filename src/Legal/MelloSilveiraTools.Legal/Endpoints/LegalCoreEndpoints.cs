using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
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
/// Maps Core, CRM, deadlines, holidays, OAB monitoring, publications, access levels, and dashboard KPI endpoints
/// under <c>/api/v1/legal/...</c>.
/// </summary>
public static class LegalCoreEndpoints
{
    /// <summary>
    /// Maps all Core/CRM and dashboard summary endpoints for <c>MelloSilveiraTools.Legal</c>.
    /// </summary>
    /// <param name="builder">Endpoint route builder receiving the routes.</param>
    /// <returns>The same <paramref name="builder"/> instance to allow chaining.</returns>
    public static IEndpointRouteBuilder MapLegalCoreEndpoints(this IEndpointRouteBuilder builder)
    {
        builder.MapLegalSoftDeleteCrud<ClientEntity, ClientFilter>(
            "/api/v1/legal/clients",
            "legal client",
            "Legal - CRM",
            AuthorizationPolicies.CompanyMember,
            AuthorizationPolicies.CompanyStaff);

        builder.MapLegalCrud<LegalLeadEntity, LegalLeadFilter>(
            "/api/v1/legal/leads",
            "legal lead",
            "Legal - CRM",
            AuthorizationPolicies.CompanyStaff,
            AuthorizationPolicies.CompanyStaff);

        RouteGroupBuilder casesGroup = builder.MapLegalSoftDeleteCrud<LegalCaseEntity, LegalCaseFilter>(
            "/api/v1/legal/cases",
            "legal case",
            "Legal - Cases",
            AuthorizationPolicies.CompanyMember,
            AuthorizationPolicies.CompanyStaff,
            mapPagedGet: false);

        casesGroup
            .MapGet("/", async (
                HttpContext httpContext,
                [FromServices] ILegalQueryService queryService,
                string? status,
                long? clientId,
                string? practiceArea,
                string? search,
                bool? includeDeleted,
                [AsParameters] Pagination pagination) => await queryService
                .GetCasesAsync(status, clientId, practiceArea, search, includeDeleted ?? false, pagination, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyMember)
            .Produces<PagedResult<LegalCaseReadDto>>(StatusCodes.Status200OK)
            .WithName("LegalReadPaged_LegalCasesJoined")
            .WithSummary("Retrieves a paginated list of legal cases joined with client and responsible user names.");

        builder.MapLegalCrud<CaseMovementEntity, CaseMovementFilter>(
            "/api/v1/legal/case-movements",
            "case movement",
            "Legal - Cases",
            AuthorizationPolicies.CompanyMember,
            AuthorizationPolicies.CompanyStaff);

        builder.MapLegalCrud<CaseTaskEntity, CaseTaskFilter>(
            "/api/v1/legal/case-tasks",
            "case task",
            "Legal - Cases",
            AuthorizationPolicies.CompanyStaff,
            AuthorizationPolicies.CompanyStaff);

        builder.MapLegalCrud<CaseCommentEntity, CaseCommentFilter>(
            "/api/v1/legal/case-comments",
            "case comment",
            "Legal - Cases",
            AuthorizationPolicies.CompanyStaff,
            AuthorizationPolicies.CompanyStaff);

        builder.MapLegalCrud<LegalDeadlineEntity, LegalDeadlineFilter>(
            "/api/v1/legal/deadlines",
            "legal deadline",
            "Legal - Deadlines",
            AuthorizationPolicies.CompanyMember,
            AuthorizationPolicies.CompanyStaff);

        builder.MapLegalCrud<CourtHolidayEntity, CourtHolidayFilter>(
            "/api/v1/legal/holidays",
            "court holiday",
            "Legal - Deadlines",
            AuthorizationPolicies.CompanyStaff,
            AuthorizationPolicies.CompanyAdmin);

        builder.MapLegalCrud<MonitoredOabEntity, MonitoredOabFilter>(
            "/api/v1/legal/monitored-oabs",
            "monitored oab",
            "Legal - DJEN",
            AuthorizationPolicies.CompanyStaff,
            AuthorizationPolicies.CompanyStaff);

        builder.MapLegalCrud<OfficialPublicationEntity, OfficialPublicationFilter>(
            "/api/v1/legal/publications",
            "official publication",
            "Legal - DJEN",
            AuthorizationPolicies.CompanyStaff,
            AuthorizationPolicies.CompanyStaff);

        builder.MapLegalCrud<UserAccessLevelEntity, UserAccessLevelFilter>(
            "/api/v1/legal/access-levels",
            "user access level",
            "Legal - Settings",
            AuthorizationPolicies.CompanyStaff,
            AuthorizationPolicies.CompanyAdmin);

        builder
            .MapGet("/api/v1/legal/dashboard/summary", async (
                HttpContext httpContext,
                [FromServices] ILegalQueryService queryService) => await queryService
                .GetDashboardSummaryAsync(httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .WithTags("Legal - Dashboard")
            .RequireAuthorization(AuthorizationPolicies.CompanyStaff)
            .Produces<Result<LegalDashboardSummaryDto>>(StatusCodes.Status200OK)
            .WithName("LegalDashboardSummary")
            .WithSummary("Returns aggregated legal dashboard KPIs in a single round-trip.");

        return builder;
    }
}
