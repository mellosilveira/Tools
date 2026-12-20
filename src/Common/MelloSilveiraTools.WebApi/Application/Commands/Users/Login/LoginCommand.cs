using MelloSilveiraTools.Core.Commands;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Security;
using MelloSilveiraTools.Core.Services.Encryption;
using MelloSilveiraTools.Core.Validators;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.WebApi.Authentication;
using MelloSilveiraTools.WebApi.Authentication.Services;
using Microsoft.Extensions.DependencyInjection;

namespace MelloSilveiraTools.WebApi.Application.Commands.Users.Login;

/// <summary>
/// Authenticates a user against persisted credentials and issues a signed and encrypted JWE token,
/// or a short-lived MFA challenge token when TOTP multi-factor authentication is enabled on the account.
/// </summary>
public sealed class LoginCommand : CommandBase<LoginRequest, Result<AuthenticationToken>>
{
    private readonly IRepository _repository;
    private readonly IEncryptionService _encryptionService;
    private readonly IAuthenticationTokenService _tokenService;
    private readonly ICurrentUserProvider _currentUserProvider;

    /// <summary>
    /// Initializes a new instance of <see cref="LoginCommand"/> using the provided user context provider.
    /// </summary>
    /// <param name="validator">Validator for login requests.</param>
    /// <param name="currentUserProvider">Provider used to scope RLS checks when verifying MFA state.</param>
    /// <param name="repository">Relational repository for looking up <see cref="UserEntity"/> and MFA records.</param>
    /// <param name="encryptionService">Password verification service.</param>
    /// <param name="tokenService">Authentication token service.</param>
    [ActivatorUtilitiesConstructor]
    public LoginCommand(
        IValidator<LoginRequest> validator,
        ICurrentUserProvider currentUserProvider,
        IRepository repository,
        IEncryptionService encryptionService,
        IAuthenticationTokenService tokenService)
        : base(validator)
    {
        _currentUserProvider = currentUserProvider;
        _repository = repository;
        _encryptionService = encryptionService;
        _tokenService = tokenService;
    }

    /// <summary>
    /// Initializes a new instance of <see cref="LoginCommand"/> without an external <see cref="ICurrentUserProvider"/>.
    /// </summary>
    /// <param name="validator">Validator for login requests.</param>
    /// <param name="repository">Relational repository for looking up <see cref="UserEntity"/> records.</param>
    /// <param name="encryptionService">Password verification service.</param>
    /// <param name="tokenService">Authentication token service.</param>
    public LoginCommand(
        IValidator<LoginRequest> validator,
        IRepository repository,
        IEncryptionService encryptionService,
        IAuthenticationTokenService tokenService)
        : this(validator, new CurrentUserProvider(), repository, encryptionService, tokenService)
    {
    }

    /// <inheritdoc/>
    protected override async Task<Result<AuthenticationToken>> ExecuteCommandAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        string identifier = request.Username.Trim();
        UserEntity? user = await FindUserByUsernameOrEmailAsync(identifier, cancellationToken).ConfigureAwait(false);

        if (user is null)
            return Result.CreateUnauthorized("Invalid username or password.");

        if (string.IsNullOrEmpty(user.PasswordHash))
            return Result.CreateUnauthorized("This account is configured for external sign-in only and cannot authenticate with a password.");

        bool passwordValid = _encryptionService.IsPasswordValid(request.Password, user.PasswordHash);
        if (!passwordValid)
            return Result.CreateUnauthorized("Invalid username or password.");

        if (!user.IsActive || string.Equals(user.Status, UserStatuses.Suspended, StringComparison.Ordinal))
            return Result.CreateForbidden("Account is suspended or inactive.");

        if (string.Equals(user.Status, UserStatuses.PendingVerification, StringComparison.Ordinal))
            return Result.CreateForbidden("Email verification is required before signing in.");

        if (string.Equals(user.Status, UserStatuses.PendingApproval, StringComparison.Ordinal))
            return Result.CreateForbidden("Account is awaiting administrator approval.");

        if (!string.Equals(user.Status, UserStatuses.Active, StringComparison.Ordinal))
            return Result.CreateForbidden("Account is not active.");

        using IDisposable userScope = _currentUserProvider.BeginScope(user.Id, isSuperuser: false);
        UserMfaSettingsEntity? mfaSettings = await _repository
            .GetFirstOrDefaultAsync<UserMfaSettingsEntity, UserMfaSettingsFilter>(
                new UserMfaSettingsFilter { UserId = user.Id, IsEnabled = true },
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (mfaSettings is not null && mfaSettings.IsEnabled)
            return _tokenService.GenerateMfaChallengeToken(user.Id, companyId: null, companyRole: null);

        return _tokenService.GenerateAccessToken(user.Id, companyId: null, companyRole: null, mfaVerified: false);
    }

    private async Task<UserEntity?> FindUserByUsernameOrEmailAsync(string identifier, CancellationToken cancellationToken)
    {
        if (identifier.Contains('@', StringComparison.Ordinal))
        {
            UserEntity? byEmail = await _repository
                .GetFirstOrDefaultAsync<UserEntity, UserFilter>(
                    new UserFilter { Email = identifier.ToLowerInvariant() },
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            if (byEmail is not null)
                return byEmail;

            return await _repository
                .GetFirstOrDefaultAsync<UserEntity, UserFilter>(
                    new UserFilter { Username = identifier },
                    cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        UserEntity? byUsername = await _repository
            .GetFirstOrDefaultAsync<UserEntity, UserFilter>(
                new UserFilter { Username = identifier },
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);

        if (byUsername is not null)
            return byUsername;

        return await _repository
            .GetFirstOrDefaultAsync<UserEntity, UserFilter>(
                new UserFilter { Email = identifier.ToLowerInvariant() },
                cancellationToken: cancellationToken)
            .ConfigureAwait(false);
    }
}
