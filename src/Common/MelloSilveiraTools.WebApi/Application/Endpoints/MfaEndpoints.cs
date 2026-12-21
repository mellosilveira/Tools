using MelloSilveiraTools.Core.ExtensionMethods;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Core.Services.Encryption;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.WebApi.Authentication;
using MelloSilveiraTools.WebApi.Authentication.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using System.Globalization;
using System.Security.Claims;

namespace MelloSilveiraTools.WebApi.Application.Endpoints;

/// <summary>
/// Response payload describing the caller's TOTP MFA enrollment state.
/// </summary>
/// <param name="IsEnabled">Whether TOTP MFA enforcement is active.</param>
/// <param name="VerifiedAt">UTC timestamp when MFA was confirmed, if enabled.</param>
public sealed record MfaStatusResponse(bool IsEnabled, DateTimeOffset? VerifiedAt);

/// <summary>
/// Response payload returned by <c>POST /api/v1/auth/mfa/setup</c>.
/// </summary>
/// <param name="Secret">Base32-encoded TOTP shared secret.</param>
/// <param name="OtpAuthUri">Provisioning URI for authenticator apps.</param>
/// <param name="RecoveryCodes">Eight single-use recovery codes (displayed once).</param>
public sealed record MfaSetupResponse(string Secret, string OtpAuthUri, string[] RecoveryCodes);

/// <summary>
/// Request payload for confirming or verifying a TOTP or recovery code.
/// </summary>
/// <param name="Code">6-digit TOTP code or recovery code.</param>
public sealed record MfaCodeRequest(string Code);

/// <summary>
/// Request payload for exchanging a short-lived MFA challenge token for a full access JWE token.
/// </summary>
/// <param name="ChallengeToken">Short-lived <c>mfa_challenge</c> token issued by login or external callback.</param>
/// <param name="Code">6-digit TOTP code or single-use recovery code.</param>
public sealed record MfaVerifyRequest(string ChallengeToken, string Code);

/// <summary>
/// Request payload for disabling MFA using either a valid TOTP code or the user's current password.
/// </summary>
/// <param name="Code">Optional 6-digit TOTP code or recovery code.</param>
/// <param name="Password">Optional current account password.</param>
public sealed record MfaDisableRequest(string? Code = null, string? Password = null);

/// <summary>
/// Maps RFC 6238 TOTP / MFA management and verification endpoints under <c>/api/v1/auth/mfa</c>.
/// </summary>
public static class MfaEndpoints
{
    /// <summary>
    /// Maps <c>GET /status</c>, <c>POST /setup</c>, <c>POST /confirm</c>, <c>POST /verify</c>, and <c>POST /disable</c>
    /// under <paramref name="pattern"/>.
    /// </summary>
    /// <param name="builder">Endpoint route builder.</param>
    /// <param name="pattern">Route prefix; defaults to <c>"/api/v1/auth/mfa"</c>.</param>
    /// <returns>The created <see cref="RouteGroupBuilder"/>.</returns>
    public static RouteGroupBuilder MapMfaEndpoints(
        this IEndpointRouteBuilder builder,
        string pattern = "/api/v1/auth/mfa")
    {
        RouteGroupBuilder group = builder.MapGroup(pattern).WithTags("MFA");

        group.MapGet("/status", async (
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository) =>
        {
            long? userId = currentUserProvider.GetCurrentUserId();
            if (userId is null)
                return Result.CreateUnauthorized("Authentication required.").ToHttpResult();

            UserMfaSettingsEntity? settings = await repository
                .GetFirstOrDefaultAsync<UserMfaSettingsEntity, UserMfaSettingsFilter>(
                    new UserMfaSettingsFilter { UserId = userId.Value },
                    cancellationToken: httpContext.RequestAborted)
                .ConfigureAwait(false);

            MfaStatusResponse response = settings is null
                ? new MfaStatusResponse(IsEnabled: false, VerifiedAt: null)
                : new MfaStatusResponse(settings.IsEnabled, settings.VerifiedAt);

            return Result.CreateSuccessOk(response).ToHttpResult();
        })
        .RequireAuthorization()
        .Produces<Result<MfaStatusResponse>>(StatusCodes.Status200OK)
        .WithName("AuthMfaStatus")
        .WithSummary("Returns the authenticated user's TOTP MFA enrollment status.");

        group.MapPost("/setup", async (
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository,
            [FromServices] ITotpService totpService,
            [FromServices] TimeProvider timeProvider) =>
        {
            long? userId = currentUserProvider.GetCurrentUserId();
            if (userId is null)
                return Result.CreateUnauthorized("Authentication required.").ToHttpResult();

            UserEntity? user = await repository.GetAsync<UserEntity>(userId.Value, httpContext.RequestAborted).ConfigureAwait(false);
            if (user is null)
                return Result.CreateUnauthorized("User account not found.").ToHttpResult();

            string secret = totpService.GenerateSecret();
            string accountLabel = !string.IsNullOrWhiteSpace(user.Email) ? user.Email : user.Username;
            string otpAuthUri = totpService.BuildOtpAuthUri(accountLabel, secret);
            string[] recoveryCodes = totpService.GenerateRecoveryCodes();

            string encryptedSecret = totpService.Encrypt(secret);
            string encryptedRecoveryCodes = totpService.EncryptRecoveryCodes(recoveryCodes);
            DateTimeOffset utcNow = timeProvider.GetUtcNow();

            UserMfaSettingsEntity? existing = await repository
                .GetFirstOrDefaultAsync<UserMfaSettingsEntity, UserMfaSettingsFilter>(
                    new UserMfaSettingsFilter { UserId = userId.Value },
                    cancellationToken: httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (existing is null)
            {
                UserMfaSettingsEntity entity = new()
                {
                    UserId = userId.Value,
                    IsEnabled = false,
                    TotpSecretEncrypted = encryptedSecret,
                    RecoveryCodesEncrypted = encryptedRecoveryCodes,
                    VerifiedAt = null,
                    UpdatedAt = utcNow
                };
                await repository.InsertAsync(entity, httpContext.RequestAborted).ConfigureAwait(false);
            }
            else
            {
                UserMfaSettingsEntity updated = existing with
                {
                    IsEnabled = false,
                    TotpSecretEncrypted = encryptedSecret,
                    RecoveryCodesEncrypted = encryptedRecoveryCodes,
                    VerifiedAt = null,
                    UpdatedAt = utcNow
                };
                await repository.TryUpdateAsync(updated, httpContext.RequestAborted).ConfigureAwait(false);
            }

            return Result.CreateSuccessOk(new MfaSetupResponse(secret, otpAuthUri, recoveryCodes)).ToHttpResult();
        })
        .RequireAuthorization()
        .Produces<Result<MfaSetupResponse>>(StatusCodes.Status200OK)
        .WithName("AuthMfaSetup")
        .WithSummary("Generates a TOTP secret, otpauth:// URI, and recovery codes for MFA enrollment.");

        group.MapPost("/confirm", async (
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository,
            [FromServices] ITotpService totpService,
            [FromServices] IAuthenticationTokenService tokenService,
            [FromServices] TimeProvider timeProvider,
            [FromBody] MfaCodeRequest request) =>
        {
            long? userId = currentUserProvider.GetCurrentUserId();
            if (userId is null)
                return Result.CreateUnauthorized("Authentication required.").ToHttpResult();

            if (string.IsNullOrWhiteSpace(request.Code))
                return Result.CreateBadRequest("TOTP verification code is required.").ToHttpResult();

            UserMfaSettingsEntity? settings = await repository
                .GetFirstOrDefaultAsync<UserMfaSettingsEntity, UserMfaSettingsFilter>(
                    new UserMfaSettingsFilter { UserId = userId.Value },
                    cancellationToken: httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (settings is null)
                return Result.CreateBadRequest("MFA setup has not been initiated.").ToHttpResult();

            string secret = totpService.Decrypt(settings.TotpSecretEncrypted);
            bool valid = totpService.VerifyCode(secret, request.Code);
            if (!valid)
                return Result.CreateUnauthorized("Invalid TOTP verification code.").ToHttpResult();

            DateTimeOffset utcNow = timeProvider.GetUtcNow();
            UserMfaSettingsEntity enabled = settings with
            {
                IsEnabled = true,
                VerifiedAt = utcNow,
                UpdatedAt = utcNow
            };
            await repository.TryUpdateAsync(enabled, httpContext.RequestAborted).ConfigureAwait(false);

            long? companyId = currentUserProvider.GetCurrentCompanyId();
            string? companyRole = currentUserProvider.GetCurrentCompanyRole();
            AuthenticationToken token = tokenService.GenerateAccessToken(userId.Value, companyId, companyRole, mfaVerified: true);
            return Result.CreateSuccessOk(token).ToHttpResult();
        })
        .RequireAuthorization()
        .Produces<Result<AuthenticationToken>>(StatusCodes.Status200OK)
        .WithName("AuthMfaConfirm")
        .WithSummary("Confirms TOTP enrollment, enables MFA, and returns an MFA-verified JWE token.");

        group.MapPost("/verify", async (
            HttpContext httpContext,
            [FromServices] IAuthenticationTokenService tokenService,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository,
            [FromServices] ITotpService totpService,
            [FromServices] TimeProvider timeProvider,
            [FromBody] MfaVerifyRequest request) =>
        {
            if (string.IsNullOrWhiteSpace(request.ChallengeToken) || string.IsNullOrWhiteSpace(request.Code))
                return Result.CreateBadRequest("Challenge token and verification code are required.").ToHttpResult();

            ValidatedTokenClaims? claims = await tokenService.ValidateAndReadClaimsAsync(request.ChallengeToken).ConfigureAwait(false);
            if (claims is null
                || !string.Equals(claims.Purpose, AuthClaimNames.PurposeMfaChallenge, StringComparison.Ordinal)
                || !long.TryParse(claims.Subject, NumberStyles.Integer, CultureInfo.InvariantCulture, out long userId)
                || userId <= 0L)
            {
                return Result.CreateUnauthorized("Invalid or expired MFA challenge token.").ToHttpResult();
            }

            UserEntity? user = await repository.GetAsync<UserEntity>(userId, httpContext.RequestAborted).ConfigureAwait(false);
            if (user is null || !user.IsActive || !string.Equals(user.Status, UserStatuses.Active, StringComparison.Ordinal))
                return Result.CreateUnauthorized("User account is inactive or suspended.").ToHttpResult();

            using IDisposable userScope = currentUserProvider.BeginScope(userId, user.IsSuperuser, claims.CompanyId, claims.CompanyRole);
            UserMfaSettingsEntity? settings = await repository
                .GetFirstOrDefaultAsync<UserMfaSettingsEntity, UserMfaSettingsFilter>(
                    new UserMfaSettingsFilter { UserId = userId, IsEnabled = true },
                    cancellationToken: httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (settings is null || !settings.IsEnabled)
                return Result.CreateUnauthorized("MFA is not enabled for this account.").ToHttpResult();

            string secret = totpService.Decrypt(settings.TotpSecretEncrypted);
            bool verified = totpService.VerifyCode(secret, request.Code);

            if (!verified)
            {
                bool consumedRecovery = totpService.TryConsumeRecoveryCode(
                    settings.RecoveryCodesEncrypted,
                    request.Code,
                    out string updatedRecoveryCodes);

                if (!consumedRecovery)
                    return Result.CreateUnauthorized("Invalid TOTP or recovery code.").ToHttpResult();

                UserMfaSettingsEntity updated = settings with
                {
                    RecoveryCodesEncrypted = updatedRecoveryCodes,
                    UpdatedAt = timeProvider.GetUtcNow()
                };
                await repository.TryUpdateAsync(updated, httpContext.RequestAborted).ConfigureAwait(false);
            }

            AuthenticationToken accessToken = tokenService.GenerateAccessToken(userId, claims.CompanyId, claims.CompanyRole, mfaVerified: true);
            return Result.CreateSuccessOk(accessToken).ToHttpResult();
        })
        .AllowAnonymous()
        .Produces<Result<AuthenticationToken>>(StatusCodes.Status200OK)
        .WithName("AuthMfaVerify")
        .WithSummary("Exchanges a short-lived MFA challenge token plus TOTP/recovery code for a full JWE token.");

        group.MapPost("/disable", async (
            HttpContext httpContext,
            [FromServices] ICurrentUserProvider currentUserProvider,
            [FromServices] IRepository repository,
            [FromServices] ITotpService totpService,
            [FromServices] IEncryptionService encryptionService,
            [FromServices] TimeProvider timeProvider,
            [FromBody] MfaDisableRequest request) =>
        {
            long? userId = currentUserProvider.GetCurrentUserId();
            if (userId is null)
                return Result.CreateUnauthorized("Authentication required.").ToHttpResult();

            if (string.IsNullOrWhiteSpace(request.Code) && string.IsNullOrWhiteSpace(request.Password))
                return Result.CreateBadRequest("A valid TOTP code or account password is required to disable MFA.").ToHttpResult();

            UserEntity? user = await repository.GetAsync<UserEntity>(userId.Value, httpContext.RequestAborted).ConfigureAwait(false);
            if (user is null)
                return Result.CreateUnauthorized("User account not found.").ToHttpResult();

            UserMfaSettingsEntity? settings = await repository
                .GetFirstOrDefaultAsync<UserMfaSettingsEntity, UserMfaSettingsFilter>(
                    new UserMfaSettingsFilter { UserId = userId.Value },
                    cancellationToken: httpContext.RequestAborted)
                .ConfigureAwait(false);

            if (settings is null || !settings.IsEnabled)
                return Result.CreateSuccessOk().ToHttpResult();

            bool authorized = false;
            if (!string.IsNullOrWhiteSpace(request.Code))
            {
                string secret = totpService.Decrypt(settings.TotpSecretEncrypted);
                authorized = totpService.VerifyCode(secret, request.Code);
            }

            if (!authorized && !string.IsNullOrWhiteSpace(request.Password) && !string.IsNullOrEmpty(user.PasswordHash))
                authorized = encryptionService.IsPasswordValid(request.Password, user.PasswordHash);

            if (!authorized)
                return Result.CreateUnauthorized("Invalid TOTP code or password.").ToHttpResult();

            UserMfaSettingsEntity disabled = settings with
            {
                IsEnabled = false,
                VerifiedAt = null,
                UpdatedAt = timeProvider.GetUtcNow()
            };
            await repository.TryUpdateAsync(disabled, httpContext.RequestAborted).ConfigureAwait(false);
            return Result.CreateSuccessOk().ToHttpResult();
        })
        .RequireAuthorization()
        .Produces<Result>(StatusCodes.Status200OK)
        .WithName("AuthMfaDisable")
        .WithSummary("Disables TOTP MFA after verifying a valid TOTP code or current account password.");

        return group;
    }
}
