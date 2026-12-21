using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Legal.Finance.Entities;
using MelloSilveiraTools.Legal.Finance.Filters;
using MelloSilveiraTools.Legal.Finance.Models;
using MelloSilveiraTools.Legal.Finance.Services;
using MelloSilveiraTools.Legal.Services;
using MelloSilveiraTools.WebApi.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace MelloSilveiraTools.Legal.Endpoints;

/// <summary>
/// Maps legal finance CRUD and transactional engine endpoints under <c>/api/v1/legal/finance/...</c>.
/// </summary>
public static class LegalFinanceEndpoints
{
    /// <summary>
    /// Maps all fee agreements, financial transactions, timesheet, billing, summary, CSV export, and BI report routes.
    /// </summary>
    /// <param name="builder">Endpoint route builder receiving the routes.</param>
    /// <returns>The same <paramref name="builder"/> instance to allow chaining.</returns>
    public static IEndpointRouteBuilder MapLegalFinanceEndpoints(this IEndpointRouteBuilder builder)
    {
        builder.MapLegalSoftDeleteCrud<FeeAgreementEntity, FeeAgreementFilter>(
            "/api/v1/legal/finance/agreements",
            "fee agreement",
            "Legal - Finance",
            AuthorizationPolicies.CompanyStaff,
            AuthorizationPolicies.FinanceAccess);

        RouteGroupBuilder transactionsGroup = builder.MapLegalSoftDeleteCrud<FinancialTransactionEntity, FinancialTransactionFilter>(
            "/api/v1/legal/finance/transactions",
            "financial transaction",
            "Legal - Finance",
            AuthorizationPolicies.CompanyMember,
            AuthorizationPolicies.FinanceAccess,
            mapPagedGet: false);

        transactionsGroup
            .MapGet("/", async (
                HttpContext httpContext,
                [FromServices] ILegalQueryService queryService,
                string? status,
                string? transactionType,
                long? clientId,
                long? caseId,
                long? feeAgreementId,
                bool? includeDeleted,
                [AsParameters] Pagination pagination) => await queryService
                .GetFinancialTransactionsAsync(status, transactionType, clientId, caseId, feeAgreementId, includeDeleted ?? false, pagination, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyMember)
            .Produces<PagedResult<FinancialTransactionReadDto>>(StatusCodes.Status200OK)
            .WithName("LegalReadPaged_FinancialTransactionsJoined")
            .WithSummary("Retrieves a paginated list of financial transactions joined with client, case, and agreement names (RLS scopes ClientPortal to own invoices).");

        RouteGroupBuilder timeEntriesGroup = builder.MapLegalSoftDeleteCrud<TimeEntryEntity, TimeEntryFilter>(
            "/api/v1/legal/finance/time-entries",
            "time entry",
            "Legal - Finance",
            AuthorizationPolicies.CompanyStaff,
            AuthorizationPolicies.CompanyStaff,
            mapPagedGet: false);

        timeEntriesGroup
            .MapGet("/", async (
                HttpContext httpContext,
                [FromServices] ILegalQueryService queryService,
                string? billingStatus,
                long? clientId,
                long? caseId,
                long? userId,
                bool? includeDeleted,
                [AsParameters] Pagination pagination) => await queryService
                .GetTimeEntriesAsync(billingStatus, clientId, caseId, userId, includeDeleted ?? false, pagination, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.CompanyStaff)
            .Produces<PagedResult<TimeEntryReadDto>>(StatusCodes.Status200OK)
            .WithName("LegalReadPaged_TimeEntriesJoined")
            .WithSummary("Retrieves a paginated list of timesheet entries joined with client, case, and user display names.");

        RouteGroupBuilder financeGroup = builder.MapGroup("/api/v1/legal/finance").WithTags("Legal - Finance");

        financeGroup
            .MapPost("/agreements/with-installments", async (
                HttpContext httpContext,
                [FromServices] ILegalFinanceService financeService,
                [FromBody] CreateAgreementWithInstallmentsRequest request) => await financeService
                .CreateAgreementWithInstallmentsAsync(request, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.FinanceAccess)
            .Produces<Result<CreateAgreementWithInstallmentsResponse>>(StatusCodes.Status201Created)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .WithName("LegalFinanceCreateAgreementWithInstallments")
            .WithSummary("Atomically creates a fee agreement and generates scheduled installment transactions.");

        financeGroup
            .MapPost("/transactions/{id:long}/settle", async (
                HttpContext httpContext,
                [FromServices] ILegalFinanceService financeService,
                long id,
                [FromBody] SettleTransactionRequest request) => await financeService
                .SettleTransactionAsync(id, request, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.FinanceAccess)
            .Produces<Result<SettleTransactionResponse>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName("LegalFinanceSettleTransaction")
            .WithSummary("Atomically settles a transaction and creates a +30-day reimbursement receivable when reimbursable.");

        financeGroup
            .MapPost("/time-entries/bill", async (
                HttpContext httpContext,
                [FromServices] ILegalFinanceService financeService,
                [FromBody] BillTimeEntriesRequest request) => await financeService
                .BillTimeEntriesAsync(request, httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.FinanceAccess)
            .Produces<Result<BillTimeEntriesResponse>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName("LegalFinanceBillTimeEntries")
            .WithSummary("Atomically bills unbilled time entries partitioned strictly by client (and optionally by case).");

        financeGroup
            .MapGet("/summary", async (
                HttpContext httpContext,
                [FromServices] ILegalFinanceService financeService) => await financeService
                .GetFinanceSummaryAsync(httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.FinanceAccess)
            .Produces<Result<FinanceSummaryResponse>>(StatusCodes.Status200OK)
            .WithName("LegalFinanceSummary")
            .WithSummary("Returns SQL-aggregated financial KPIs and 6-month cashflow series.");

        financeGroup
            .MapGet("/export-csv", async (
                HttpContext httpContext,
                [FromServices] ILegalFinanceService financeService,
                [FromServices] TimeProvider timeProvider,
                string? status,
                string? transactionType) =>
            {
                string stamp = timeProvider.GetUtcNow().ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture);
                httpContext.Response.ContentType = "text/csv; charset=utf-8";
                httpContext.Response.Headers.ContentDisposition = $"attachment; filename=\"financeiro-{stamp}.csv\"";
                await financeService
                    .ExportTransactionsCsvAsync(httpContext.Response.Body, status, transactionType, httpContext.RequestAborted)
                    .ConfigureAwait(false);
                return Results.Empty;
            })
            .RequireAuthorization(AuthorizationPolicies.FinanceAccess)
            .WithName("LegalFinanceExportCsv")
            .WithSummary("Streams an RFC-4180 semicolon-separated CSV export of non-deleted financial transactions.");

        financeGroup
            .MapGet("/reports", async (
                HttpContext httpContext,
                [FromServices] ILegalFinanceService financeService) => await financeService
                .GetReportsSummaryAsync(httpContext.RequestAborted)
                .ToHttpResultAsync()
                .ConfigureAwait(false))
            .RequireAuthorization(AuthorizationPolicies.FinanceAccess)
            .Produces<Result<ReportsSummaryResponse>>(StatusCodes.Status200OK)
            .WithName("LegalFinanceReports")
            .WithSummary("Returns aggregated portfolio, productivity, and client profitability BI report data.");

        return builder;
    }
}
