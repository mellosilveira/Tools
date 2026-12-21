using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Services.Email;
using MelloSilveiraTools.Core.Services.Encryption;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.WebApi.Authentication.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.WebApi.Application.Endpoints;

/// <summary>
/// Request payload carrying an email address for password-reset or email-verification dispatch.
/// </summary>
/// <param name="Email">Target account email address.</param>
public sealed record EmailActionRequest(string Email);

/// <summary>
/// Request payload for resetting a user's password via a single-use action token.
/// </summary>
/// <param name="Token">Single-use plaintext reset token.</param>
/// <param name="NewPassword">New password to hash and persist.</param>
public sealed record ResetPasswordRequest(string Token, string NewPassword);

/// <summary>
/// Request payload for verifying an email address via a single-use action token.
/// </summary>
/// <param name="Token">Single-use plaintext verification token.</param>
public sealed record VerifyEmailRequest(string Token);

/// <summary>
/// Response payload returned by account-recovery dispatch endpoints.
/// </summary>
/// <param name="Message">Generic status guidance (safe against user enumeration).</param>
/// <param name="DevToken">Plaintext token emitted strictly in Development when email delivery is unconfigured.</param>
public sealed record ActionDispatchResponse(string Message, string? DevToken = null);

/// <summary>
/// Maps single-use action-token endpoints for password reset and email verification under <c>/api/v1/auth</c>.
/// </summary>
public static class AccountRecoveryEndpoints
{
    /// <summary>
    /// Maps <c>POST /forgot-password</c>, <c>POST /reset-password</c>, <c>POST /verify-email</c>,
    /// and <c>POST /resend-verification</c> under <paramref name="pattern"/>.
    /// </summary>
    /// <param name="builder">Endpoint route builder.</param>
    /// <param name="pattern">Route prefix; defaults to <c>"/api/v1/auth"</c>.</param>
    /// <returns>The created <see cref="RouteGroupBuilder"/>.</returns>
    public static RouteGroupBuilder MapAccountRecoveryEndpoints(
        this IEndpointRouteBuilder builder,
        string pattern = "/api/v1/auth")
    {
        RouteGroupBuilder group = builder.MapGroup(pattern).WithTags("Auth");

        group.MapPost("/forgot-password", async (
            HttpContext httpContext,
            [FromServices] IRepository repository,
            [FromServices] IActionTokenService actionTokenService,
            [FromServices] IHostEnvironment environment,
            [FromServices] ILoggerFactory loggerFactory,
            [FromBody] EmailActionRequest request) =>
        {
            const string genericMessage = "If an account exists for the supplied email, a password reset link has been sent.";
            if (string.IsNullOrWhiteSpace(request.Email))
                return Result.CreateBadRequest("Email address is required.").ToHttpResult();

            string normalizedEmail = request.Email.Trim().ToLowerInvariant();
            UserEntity? user = await repository
                .GetFirstOrDefaultAsync<UserEntity, UserFilter>(
                    new UserFilter { Email = normalizedEmail },
                    cancellationToken: httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (user is null)
                return Result.CreateSuccessOk(new ActionDispatchResponse(genericMessage)).ToHttpResult();

            IssuedActionToken issued = await actionTokenService
                .IssueAsync(user.Id, ActionTokenPurposes.PasswordReset, cancellationToken: httpContext.RequestAborted)
                .ConfigureAwait(false);

            IEmailService? emailService = httpContext.RequestServices.GetService<IEmailService>();
            bool emailSent = false;
            if (emailService is not null)
            {
                try
                {
                    emailSent = await emailService.SendAsync(
                        normalizedEmail,
                        "Password Reset Request",
                        $"Use this single-use token to reset your password (valid for 1 hour): <code>{issued.PlaintextToken}</code>",
                        isBodyHtml: true).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    ILogger logger = loggerFactory.CreateLogger("AccountRecoveryEndpoints");
                    logger.LogWarning(ex, "Failed to dispatch password reset email for user {UserId}.", user.Id);
                }
            }

            string? devToken = !emailSent && environment.IsDevelopment() ? issued.PlaintextToken : null;
            return Result.CreateSuccessOk(new ActionDispatchResponse(genericMessage, devToken)).ToHttpResult();
        })
        .AllowAnonymous()
        .Produces<Result<ActionDispatchResponse>>(StatusCodes.Status200OK)
        .WithName("AuthForgotPassword")
        .WithSummary("Issues a single-use password reset token (1h TTL) and dispatches email when configured.");

        group.MapPost("/reset-password", async (
            HttpContext httpContext,
            [FromServices] IActionTokenService actionTokenService,
            [FromServices] IRepository repository,
            [FromServices] IEncryptionService encryptionService,
            [FromBody] ResetPasswordRequest request) =>
        {
            if (string.IsNullOrWhiteSpace(request.Token) || string.IsNullOrWhiteSpace(request.NewPassword))
                return Result.CreateBadRequest("Token and new password are required.").ToHttpResult();

            if (request.NewPassword.Length < 8)
                return Result.CreateBadRequest("New password must be at least 8 characters long.").ToHttpResult();

            UserActionTokenEntity? consumed = await actionTokenService
                .ConsumeAsync(request.Token, ActionTokenPurposes.PasswordReset, httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (consumed is null)
                return Result.CreateBadRequest("Invalid, expired, or already-used password reset token.").ToHttpResult();

            UserEntity? user = await repository.GetAsync<UserEntity>(consumed.UserId, httpContext.RequestAborted).ConfigureAwait(false);
            if (user is null)
                return Result.CreateNotFound("Associated user account was not found.").ToHttpResult();

            string newHash = encryptionService.GeneratePasswordHash(request.NewPassword);
            UserEntity updated = user with { PasswordHash = newHash };
            await repository.TryUpdateAsync(updated, httpContext.RequestAborted).ConfigureAwait(false);
            return Result.CreateSuccessOk().ToHttpResult();
        })
        .AllowAnonymous()
        .Produces<Result>(StatusCodes.Status200OK)
        .WithName("AuthResetPassword")
        .WithSummary("Consumes a single-use password reset token and updates the user's PBKDF2 password hash.");

        group.MapPost("/verify-email", async (
            HttpContext httpContext,
            [FromServices] IActionTokenService actionTokenService,
            [FromServices] IRepository repository,
            [FromBody] VerifyEmailRequest request) =>
        {
            if (string.IsNullOrWhiteSpace(request.Token))
                return Result.CreateBadRequest("Verification token is required.").ToHttpResult();

            UserActionTokenEntity? consumed = await actionTokenService
                .ConsumeAsync(request.Token, ActionTokenPurposes.EmailVerification, httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (consumed is null)
                return Result.CreateBadRequest("Invalid, expired, or already-used email verification token.").ToHttpResult();

            UserEntity? user = await repository.GetAsync<UserEntity>(consumed.UserId, httpContext.RequestAborted).ConfigureAwait(false);
            if (user is null)
                return Result.CreateNotFound("Associated user account was not found.").ToHttpResult();

            string nextStatus = string.Equals(user.Status, UserStatuses.PendingVerification, StringComparison.Ordinal)
                ? UserStatuses.Active
                : user.Status;

            UserEntity updated = user with { EmailVerified = true, Status = nextStatus };
            await repository.TryUpdateAsync(updated, httpContext.RequestAborted).ConfigureAwait(false);
            return Result.CreateSuccessOk().ToHttpResult();
        })
        .AllowAnonymous()
        .Produces<Result>(StatusCodes.Status200OK)
        .WithName("AuthVerifyEmail")
        .WithSummary("Consumes a single-use email verification token and marks the email address verified.");

        group.MapPost("/resend-verification", async (
            HttpContext httpContext,
            [FromServices] IRepository repository,
            [FromServices] IActionTokenService actionTokenService,
            [FromServices] IHostEnvironment environment,
            [FromServices] ILoggerFactory loggerFactory,
            [FromBody] EmailActionRequest request) =>
        {
            const string genericMessage = "If the email is registered and unverified, a verification link has been sent.";
            if (string.IsNullOrWhiteSpace(request.Email))
                return Result.CreateBadRequest("Email address is required.").ToHttpResult();

            string normalizedEmail = request.Email.Trim().ToLowerInvariant();
            UserEntity? user = await repository
                .GetFirstOrDefaultAsync<UserEntity, UserFilter>(
                    new UserFilter { Email = normalizedEmail },
                    cancellationToken: httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (user is null || user.EmailVerified)
                return Result.CreateSuccessOk(new ActionDispatchResponse(genericMessage)).ToHttpResult();

            IssuedActionToken issued = await actionTokenService
                .IssueAsync(user.Id, ActionTokenPurposes.EmailVerification, cancellationToken: httpContext.RequestAborted)
                .ConfigureAwait(false);

            IEmailService? emailService = httpContext.RequestServices.GetService<IEmailService>();
            bool emailSent = false;
            if (emailService is not null)
            {
                try
                {
                    emailSent = await emailService.SendAsync(
                        normalizedEmail,
                        "Verify Your Email Address",
                        $"Use this single-use token to verify your email (valid for 24 hours): <code>{issued.PlaintextToken}</code>",
                        isBodyHtml: true).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    ILogger logger = loggerFactory.CreateLogger("AccountRecoveryEndpoints");
                    logger.LogWarning(ex, "Failed to dispatch verification email for user {UserId}.", user.Id);
                }
            }

            string? devToken = !emailSent && environment.IsDevelopment() ? issued.PlaintextToken : null;
            return Result.CreateSuccessOk(new ActionDispatchResponse(genericMessage, devToken)).ToHttpResult();
        })
        .AllowAnonymous()
        .Produces<Result<ActionDispatchResponse>>(StatusCodes.Status200OK)
        .WithName("AuthResendVerification")
        .WithSummary("Re-issues a single-use email verification token (24h TTL).");

        return group;
    }
}
