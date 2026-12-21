using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Legal.Finance.Entities;
using MelloSilveiraTools.Legal.Integrations.Banking;
using MelloSilveiraTools.WebApi.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using System.Text;

namespace MelloSilveiraTools.Legal.Integrations.Endpoints;

/// <summary>
/// Maps anonymous signed webhook ingestion (<c>POST /api/v1/legal/webhooks/{provider}</c>)
/// and tenant-scoped banking &amp; reconciliation routes (<c>/api/v1/legal/banking/...</c>).
/// </summary>
public static class LegalBankingEndpoints
{
    /// <summary>
    /// Maps all Fase 6 banking, OFX import, webhook inbox, charge/subscription, and reconciliation endpoints.
    /// </summary>
    /// <param name="builder">Endpoint route builder receiving the routes.</param>
    /// <returns>The same <paramref name="builder"/> instance to allow chaining.</returns>
    public static IEndpointRouteBuilder MapLegalBankingEndpoints(this IEndpointRouteBuilder builder)
    {
        MapWebhookIngestion(builder);
        MapBankingOperations(builder);
        return builder;
    }

    private static void MapWebhookIngestion(IEndpointRouteBuilder builder)
    {
        builder
            .MapPost("/api/v1/legal/webhooks/{provider}", async (
                HttpContext httpContext,
                [FromServices] IBankingReconciliationService bankingService,
                string provider) =>
            {
                using StreamReader reader = new(httpContext.Request.Body, Encoding.UTF8);
                string rawPayload = await reader.ReadToEndAsync(httpContext.RequestAborted).ConfigureAwait(false);
                string? signature = ResolveSignatureHeader(httpContext.Request.Headers);

                Result<EnqueueWebhookResult> result = await bankingService
                    .EnqueueWebhookAsync(provider, rawPayload, signature, httpContext.RequestAborted)
                    .ConfigureAwait(false);

                if (!result.Success)
                    return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);

                bool returnOk = bankingService.ShouldReturn200OkOnWebhook(provider);
                return returnOk
                    ? Results.Ok(result)
                    : Results.Accepted(value: result);
            })
            .AllowAnonymous()
            .WithTags("Legal - Webhooks")
            .Produces<Result<EnqueueWebhookResult>>(StatusCodes.Status202Accepted)
            .Produces<Result<EnqueueWebhookResult>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status401Unauthorized)
            .WithName("LegalWebhookIngest")
            .WithSummary("Verifies HMAC signature and idempotently enqueues an inbound payment/banking webhook.");
    }

    private static void MapBankingOperations(IEndpointRouteBuilder builder)
    {
        RouteGroupBuilder group = builder
            .MapGroup("/api/v1/legal/banking")
            .WithTags("Legal - Banking")
            .RequireAuthorization(AuthorizationPolicies.FinanceAccess);

        group
            .MapGet("/accounts", async (
                HttpContext httpContext,
                [FromServices] IBankingReconciliationService bankingService,
                [FromServices] ICurrentUserProvider currentUserProvider) =>
            {
                long companyId = currentUserProvider.GetCurrentCompanyId() ?? 0;
                Result<IReadOnlyList<BankAccountEntity>> result = await bankingService
                    .GetBankAccountsAsync(companyId, httpContext.RequestAborted)
                    .ConfigureAwait(false);
                return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<IReadOnlyList<BankAccountEntity>>>(StatusCodes.Status200OK)
            .WithName("LegalBankingListAccounts")
            .WithSummary("Lists active logical bank accounts for the current tenant.");

        group
            .MapPost("/accounts", async (
                HttpContext httpContext,
                [FromServices] IBankingReconciliationService bankingService,
                [FromServices] ICurrentUserProvider currentUserProvider,
                [FromBody] CreateBankAccountRequest request) =>
            {
                long companyId = currentUserProvider.GetCurrentCompanyId() ?? 0;
                long? actorUserId = currentUserProvider.GetCurrentUserId();
                Result<BankAccountEntity> result = await bankingService
                    .CreateBankAccountAsync(companyId, actorUserId, request, httpContext.RequestAborted)
                    .ConfigureAwait(false);
                return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<BankAccountEntity>>(StatusCodes.Status201Created)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .WithName("LegalBankingCreateAccount")
            .WithSummary("Creates a logical tenant bank account.");

        group
            .MapDelete("/accounts/{id:long}", async (
                HttpContext httpContext,
                [FromServices] IBankingReconciliationService bankingService,
                [FromServices] ICurrentUserProvider currentUserProvider,
                long id) =>
            {
                long companyId = currentUserProvider.GetCurrentCompanyId() ?? 0;
                long? actorUserId = currentUserProvider.GetCurrentUserId();
                Result<bool> result = await bankingService
                    .SoftDeleteBankAccountAsync(companyId, actorUserId, id, httpContext.RequestAborted)
                    .ConfigureAwait(false);
                return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<bool>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName("LegalBankingDeleteAccount")
            .WithSummary("Soft-deletes a tenant bank account.");

        group
            .MapPost("/accounts/{id:long}/connection", async (
                HttpContext httpContext,
                [FromServices] IBankingReconciliationService bankingService,
                [FromServices] ICurrentUserProvider currentUserProvider,
                long id,
                [FromBody] UpsertBankConnectionRequest request) =>
            {
                long companyId = currentUserProvider.GetCurrentCompanyId() ?? 0;
                long? actorUserId = currentUserProvider.GetCurrentUserId();
                Result<BankConnectionStatusDto> result = await bankingService
                    .UpsertBankConnectionAsync(companyId, actorUserId, id, request, httpContext.RequestAborted)
                    .ConfigureAwait(false);
                return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);
            })
            .RequireAuthorization(AuthorizationPolicies.CompanyAdmin)
            .Produces<Result<BankConnectionStatusDto>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName("LegalBankingUpsertConnection")
            .WithSummary("Encrypts and saves provider credentials for a bank account (CompanyAdmin only, never returns plaintext).");

        group
            .MapPost("/accounts/{id:long}/sync", async (
                HttpContext httpContext,
                [FromServices] IBankingReconciliationService bankingService,
                [FromServices] ICurrentUserProvider currentUserProvider,
                long id) =>
            {
                long companyId = currentUserProvider.GetCurrentCompanyId() ?? 0;
                long? actorUserId = currentUserProvider.GetCurrentUserId();
                Result<BankSyncSummary> result = await bankingService
                    .SyncBankAccountAsync(companyId, id, actorUserId, httpContext.RequestAborted)
                    .ConfigureAwait(false);
                return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<BankSyncSummary>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName("LegalBankingSyncAccount")
            .WithSummary("Synchronizes balance and statement entries on-demand via the account's read-only IBankProvider.");

        group
            .MapPost("/accounts/{id:long}/import-ofx", async (
                HttpContext httpContext,
                [FromServices] IBankingReconciliationService bankingService,
                [FromServices] ICurrentUserProvider currentUserProvider,
                long id) =>
            {
                long companyId = currentUserProvider.GetCurrentCompanyId() ?? 0;
                long? actorUserId = currentUserProvider.GetCurrentUserId();

                Stream inputStream;
                if (httpContext.Request.HasFormContentType)
                {
                    IFormCollection form = await httpContext.Request.ReadFormAsync(httpContext.RequestAborted).ConfigureAwait(false);
                    IFormFile? file = form.Files.GetFile("file") ?? form.Files.FirstOrDefault();
                    if (file is null || file.Length == 0)
                        return await Task.FromResult<Result>(Result.CreateBadRequest("Envie um arquivo .ofx válido.")).ToHttpResultAsync().ConfigureAwait(false);

                    inputStream = file.OpenReadStream();
                }
                else
                {
                    inputStream = httpContext.Request.Body;
                }

                await using (inputStream)
                {
                    Result<OfxImportSummary> result = await bankingService
                        .ImportOfxAsync(companyId, id, inputStream, actorUserId, httpContext.RequestAborted)
                        .ConfigureAwait(false);
                    return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);
                }
            })
            .DisableAntiforgery()
            .Produces<Result<OfxImportSummary>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName("LegalBankingImportOfx")
            .WithSummary("Imports an OFX 1.x SGML or 2.x XML statement via multipart upload or raw text body.");

        group
            .MapGet("/transactions", async (
                HttpContext httpContext,
                [FromServices] IBankingReconciliationService bankingService,
                [FromServices] ICurrentUserProvider currentUserProvider,
                long? bankAccountId,
                string? status) =>
            {
                long companyId = currentUserProvider.GetCurrentCompanyId() ?? 0;
                Result<IReadOnlyList<BankTransactionEntity>> result = await bankingService
                    .GetBankTransactionsAsync(companyId, bankAccountId, status, httpContext.RequestAborted)
                    .ConfigureAwait(false);
                return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<IReadOnlyList<BankTransactionEntity>>>(StatusCodes.Status200OK)
            .WithName("LegalBankingListTransactions")
            .WithSummary("Lists bank statement entries filterable by bankAccountId and reconciliation status.");

        group
            .MapGet("/reconciliation/candidates", async (
                HttpContext httpContext,
                [FromServices] IBankingReconciliationService bankingService,
                [FromServices] ICurrentUserProvider currentUserProvider,
                long? bankAccountId) =>
            {
                long companyId = currentUserProvider.GetCurrentCompanyId() ?? 0;
                Result<IReadOnlyList<ReconciliationCandidateGroup>> result = await bankingService
                    .GetReconciliationCandidatesAsync(companyId, bankAccountId, httpContext.RequestAborted)
                    .ConfigureAwait(false);
                return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<IReadOnlyList<ReconciliationCandidateGroup>>>(StatusCodes.Status200OK)
            .WithName("LegalBankingReconciliationCandidates")
            .WithSummary("Returns pending bank transactions paired with scored 1-click reconciliation candidates.");

        group
            .MapPost("/reconciliation/match", async (
                HttpContext httpContext,
                [FromServices] IBankingReconciliationService bankingService,
                [FromServices] ICurrentUserProvider currentUserProvider,
                [FromBody] ManualReconcileRequest request) =>
            {
                long companyId = currentUserProvider.GetCurrentCompanyId() ?? 0;
                long? actorUserId = currentUserProvider.GetCurrentUserId();
                Result<ManualReconcileResponse> result = await bankingService
                    .ReconcileManualAsync(companyId, actorUserId, request, httpContext.RequestAborted)
                    .ConfigureAwait(false);
                return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<ManualReconcileResponse>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .WithName("LegalBankingReconciliationMatch")
            .WithSummary("Applies atomic cent-exact N:M reconciliation with optional adjustment amount and reason.");

        group
            .MapPost("/reconciliation/ignore/{bankTransactionId:long}", async (
                HttpContext httpContext,
                [FromServices] IBankingReconciliationService bankingService,
                [FromServices] ICurrentUserProvider currentUserProvider,
                long bankTransactionId) =>
            {
                long companyId = currentUserProvider.GetCurrentCompanyId() ?? 0;
                long? actorUserId = currentUserProvider.GetCurrentUserId();
                Result<bool> result = await bankingService
                    .IgnoreBankTransactionAsync(companyId, actorUserId, bankTransactionId, httpContext.RequestAborted)
                    .ConfigureAwait(false);
                return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<bool>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName("LegalBankingReconciliationIgnore")
            .WithSummary("Marks a pending bank transaction as ignored.");

        group
            .MapPost("/reconciliation/process-inbox", async (
                HttpContext httpContext,
                [FromServices] IBankingReconciliationService bankingService) =>
            {
                Result<WebhookInboxSummary> result = await bankingService
                    .ProcessPendingWebhooksAsync(cancellationToken: httpContext.RequestAborted)
                    .ConfigureAwait(false);
                return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<WebhookInboxSummary>>(StatusCodes.Status200OK)
            .WithName("LegalBankingProcessInbox")
            .WithSummary("Triggers on-demand processing of pending webhook_events inbox rows.");

        group
            .MapPost("/charges/{financialTransactionId:long}", async (
                HttpContext httpContext,
                [FromServices] IBankingReconciliationService bankingService,
                [FromServices] ICurrentUserProvider currentUserProvider,
                long financialTransactionId,
                [FromBody] CreateChargeEndpointRequest? request) =>
            {
                long companyId = currentUserProvider.GetCurrentCompanyId() ?? 0;
                long? actorUserId = currentUserProvider.GetCurrentUserId();
                Result<PaymentChargeResult> result = await bankingService
                    .CreatePaymentChargeAsync(
                        companyId,
                        financialTransactionId,
                        request?.PaymentMethod,
                        request?.Provider,
                        actorUserId,
                        httpContext.RequestAborted)
                    .ConfigureAwait(false);
                return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<PaymentChargeResult>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName("LegalBankingCreateCharge")
            .WithSummary("Emits a PIX, Boleto, or Card charge via Pagar.me V5 and updates the ledger transaction.");

        group
            .MapPost("/subscriptions/{feeAgreementId:long}", async (
                HttpContext httpContext,
                [FromServices] IBankingReconciliationService bankingService,
                [FromServices] ICurrentUserProvider currentUserProvider,
                long feeAgreementId,
                [FromBody] CreateSubscriptionEndpointRequest? request) =>
            {
                long companyId = currentUserProvider.GetCurrentCompanyId() ?? 0;
                long? actorUserId = currentUserProvider.GetCurrentUserId();
                Result<PaymentSubscriptionResult> result = await bankingService
                    .CreateAgreementSubscriptionAsync(
                        companyId,
                        feeAgreementId,
                        request?.PaymentMethod,
                        request?.Provider,
                        request?.BillingCycles,
                        actorUserId,
                        httpContext.RequestAborted)
                    .ConfigureAwait(false);
                return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);
            })
            .Produces<Result<PaymentSubscriptionResult>>(StatusCodes.Status200OK)
            .Produces<Result>(StatusCodes.Status400BadRequest)
            .Produces<Result>(StatusCodes.Status404NotFound)
            .WithName("LegalBankingCreateSubscription")
            .WithSummary("Creates a recurring subscription via Pagar.me V5 for a partido_mensal fee agreement.");

        group
            .MapGet("/webhooks", async (
                HttpContext httpContext,
                [FromServices] IBankingReconciliationService bankingService,
                [FromServices] ICurrentUserProvider currentUserProvider,
                string? status) =>
            {
                long companyId = currentUserProvider.GetCurrentCompanyId() ?? 0;
                Result<IReadOnlyList<WebhookEventEntity>> result = await bankingService
                    .GetWebhookEventsAsync(companyId, status, httpContext.RequestAborted)
                    .ConfigureAwait(false);
                return await Task.FromResult(result).ToHttpResultAsync().ConfigureAwait(false);
            })
            .RequireAuthorization(AuthorizationPolicies.CompanyAdmin)
            .Produces<Result<IReadOnlyList<WebhookEventEntity>>>(StatusCodes.Status200OK)
            .WithName("LegalBankingListWebhooks")
            .WithSummary("Lists tenant webhook inbox events, statuses, and attempts (CompanyAdmin only).");
    }

    private static string? ResolveSignatureHeader(IHeaderDictionary headers)
    {
        if (headers.TryGetValue("X-Hub-Signature-256", out Microsoft.Extensions.Primitives.StringValues hubSig))
            return hubSig.ToString();

        if (headers.TryGetValue("X-PagarMe-Signature", out Microsoft.Extensions.Primitives.StringValues pagarmeSig))
            return pagarmeSig.ToString();

        if (headers.TryGetValue("X-Stone-Signature", out Microsoft.Extensions.Primitives.StringValues stoneSig))
            return stoneSig.ToString();

        if (headers.TryGetValue("X-Webhook-Signature", out Microsoft.Extensions.Primitives.StringValues genericSig))
            return genericSig.ToString();

        return null;
    }
}
