using MelloSilveiraTools.Core.Commands;
using MelloSilveiraTools.Core.Models;
using MelloSilveiraTools.Core.Services.Email;
using MelloSilveiraTools.Core.Services.Encryption;
using MelloSilveiraTools.Core.Validators;
using MelloSilveiraTools.Database.RelationalDatabase.Models;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Entities;
using MelloSilveiraTools.Database.RelationalDatabase.Models.Filters;
using MelloSilveiraTools.Database.Repositories;
using MelloSilveiraTools.WebApi.Authentication;
using MelloSilveiraTools.WebApi.Authentication.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace MelloSilveiraTools.WebApi.Application.Commands.Users.Register;

/// <summary>
/// Registers a new user in the database with a salted PBKDF2 password hash, optional email/full name metadata,
/// and issues a JWE token. When an email is supplied, an <c>email_verification</c> action token is emitted
/// via <see cref="IActionTokenService"/> and dispatched through <see cref="IEmailService"/> when configured.
/// </summary>
public sealed class RegisterUserCommand : CommandBase<RegisterUserRequest, Result<AuthenticationToken>>
{
    private readonly ILogger<RegisterUserCommand>? _logger;
    private readonly IRepository _repository;
    private readonly IEncryptionService _encryptionService;
    private readonly IAuthenticationTokenService _tokenService;
    private readonly IActionTokenService? _actionTokenService;
    private readonly IEmailService? _emailService;

    /// <summary>
    /// Initializes a new instance of <see cref="RegisterUserCommand"/> with optional verification email support.
    /// </summary>
    /// <param name="logger">Optional logger for non-secret diagnostic events.</param>
    /// <param name="validator">Validator for registration requests.</param>
    /// <param name="repository">Relational repository for persisting <see cref="UserEntity"/> records.</param>
    /// <param name="encryptionService">Password hashing service.</param>
    /// <param name="tokenService">Authentication token service.</param>
    /// <param name="actionTokenService">Optional action token service for <c>email_verification</c> tokens.</param>
    /// <param name="emailService">Optional email service used to deliver verification tokens.</param>
    [ActivatorUtilitiesConstructor]
    public RegisterUserCommand(
        ILogger<RegisterUserCommand>? logger,
        IValidator<RegisterUserRequest> validator,
        IRepository repository,
        IEncryptionService encryptionService,
        IAuthenticationTokenService tokenService,
        IActionTokenService? actionTokenService,
        IEmailService? emailService)
        : base(validator)
    {
        _logger = logger;
        _repository = repository;
        _encryptionService = encryptionService;
        _tokenService = tokenService;
        _actionTokenService = actionTokenService;
        _emailService = emailService;
    }

    /// <summary>
    /// Initializes a new instance of <see cref="RegisterUserCommand"/> for backward-compatible username-only callers.
    /// </summary>
    /// <param name="validator">Validator for registration requests.</param>
    /// <param name="repository">Relational repository for persisting <see cref="UserEntity"/> records.</param>
    /// <param name="encryptionService">Password hashing service.</param>
    /// <param name="tokenService">Authentication token service.</param>
    public RegisterUserCommand(
        IValidator<RegisterUserRequest> validator,
        IRepository repository,
        IEncryptionService encryptionService,
        IAuthenticationTokenService tokenService)
        : this(null, validator, repository, encryptionService, tokenService, null, null)
    {
    }

    /// <inheritdoc/>
    protected override async Task<Result<AuthenticationToken>> ExecuteCommandAsync(
        RegisterUserRequest request,
        CancellationToken cancellationToken = default)
    {
        string username = request.Username.Trim();

        UserEntity? existingUser = await _repository
            .GetFirstOrDefaultAsync<UserEntity, UserFilter>(new UserFilter { Username = username }, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        if (existingUser is not null)
            return Result.CreateError(StatusCode.Conflict, $"Username '{username}' is already registered.");

        string? normalizedEmail = string.IsNullOrWhiteSpace(request.Email)
            ? null
            : request.Email.Trim().ToLowerInvariant();

        if (normalizedEmail is not null)
        {
            UserEntity? existingByEmail = await _repository
                .GetFirstOrDefaultAsync<UserEntity, UserFilter>(new UserFilter { Email = normalizedEmail }, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
            if (existingByEmail is not null)
                return Result.CreateError(StatusCode.Conflict, $"Email '{normalizedEmail}' is already registered.");
        }

        string? fullName = string.IsNullOrWhiteSpace(request.FullName)
            ? null
            : request.FullName.Trim();

        string passwordHash = _encryptionService.GeneratePasswordHash(request.Password);
        UserEntity newUser = new()
        {
            Username = username,
            PasswordHash = passwordHash,
            Email = normalizedEmail,
            EmailVerified = false,
            FullName = fullName,
            IsActive = true,
            Status = UserStatuses.Active
        };

        Result<long> insertResult = await _repository.TryInsertAsync(newUser, cancellationToken).ConfigureAwait(false);
        if (!insertResult.Success)
            return Result.CreateError(insertResult.StatusCode, $"Failed to register user: {insertResult.JoinedMessages}");

        if (normalizedEmail is not null && _actionTokenService is not null)
        {
            await EmitEmailVerificationTokenAsync(insertResult.Data, normalizedEmail, cancellationToken).ConfigureAwait(false);
        }

        return _tokenService.Generate(insertResult.Data);
    }

    private async Task EmitEmailVerificationTokenAsync(long userId, string normalizedEmail, CancellationToken cancellationToken)
    {
        IssuedActionToken verificationToken = await _actionTokenService!
            .IssueAsync(userId, ActionTokenPurposes.EmailVerification, companyId: null, metadataJson: null, cancellationToken)
            .ConfigureAwait(false);

        if (_emailService is null)
        {
            _logger?.LogInformation(
                "Email verification token issued for user {UserId}; email service is not configured so no verification email was dispatched.",
                userId);
            return;
        }

        try
        {
            await _emailService.SendAsync(
                normalizedEmail,
                "Verify Your Email Address",
                $"Please verify your email address using this single-use token: <code>{verificationToken.PlaintextToken}</code>",
                isBodyHtml: true).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Failed to send email verification message for user {UserId}.", userId);
        }
    }
}
