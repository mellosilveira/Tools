using System.Security.Cryptography;
using System.Text;

namespace MelloSilveiraTools.WebApi.Authentication.External;

/// <summary>
/// Deterministic offline OAuth/OIDC provider used when <see cref="ExternalAuthSettings.UseMockProviders"/> is <see langword="true"/>.
/// </summary>
/// <param name="providerName">Canonical provider identifier.</param>
/// <param name="secondaryLinkOnly">Whether anonymous account creation is prohibited for this provider.</param>
public sealed class MockExternalAuthProvider(string providerName, bool secondaryLinkOnly) : IExternalAuthProvider
{
    /// <inheritdoc/>
    public string ProviderName { get; } = providerName;

    /// <inheritdoc/>
    public bool SecondaryLinkOnly { get; } = secondaryLinkOnly;

    /// <inheritdoc/>
    public bool IsMock => true;

    /// <inheritdoc/>
    public string BuildAuthorizationUrl(ExternalAuthorizationRequest request)
    {
        string escapedRedirect = Uri.EscapeDataString(request.RedirectUri);
        string escapedState = Uri.EscapeDataString(request.State);
        string escapedChallenge = Uri.EscapeDataString(request.CodeChallenge);
        return $"https://mock-oauth.local/{ProviderName}/authorize?redirect_uri={escapedRedirect}&state={escapedState}&code_challenge={escapedChallenge}&code_challenge_method=S256";
    }

    /// <inheritdoc/>
    public Task<ExternalUserIdentity?> ExchangeCodeForIdentityAsync(ExternalTokenExchangeRequest request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            return Task.FromResult<ExternalUserIdentity?>(null);

        string trimmedCode = request.Code.Trim();
        string subjectId;
        string email;
        string fullName;

        // Deterministic format supported for automated tests: "mock:<subjectId>:<email>[:<fullName>]"
        if (trimmedCode.StartsWith("mock:", StringComparison.OrdinalIgnoreCase))
        {
            string[] parts = trimmedCode.Split(':', 4);
            subjectId = parts.Length > 1 && !string.IsNullOrWhiteSpace(parts[1]) ? parts[1] : $"{ProviderName}-user";
            email = parts.Length > 2 && !string.IsNullOrWhiteSpace(parts[2]) ? parts[2] : $"{subjectId}@{ProviderName}.mock.local";
            fullName = parts.Length > 3 && !string.IsNullOrWhiteSpace(parts[3]) ? parts[3] : $"Mock {ProviderName} User";
        }
        else
        {
            byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{ProviderName}:{trimmedCode}"));
            string shortHash = Convert.ToHexStringLower(hash)[..12];
            subjectId = $"mock-{ProviderName}-{shortHash}";
            email = string.Equals(ProviderName, "apple", StringComparison.Ordinal)
                ? $"{shortHash}@privaterelay.appleid.com"
                : $"{shortHash}@{ProviderName}.mock.local";
            fullName = $"Mock {ProviderName} User";
        }

        ExternalUserIdentity identity = new(
            ProviderName,
            subjectId,
            email,
            EmailVerified: true,
            FullName: fullName,
            AvatarUrl: null);

        return Task.FromResult<ExternalUserIdentity?>(identity);
    }
}
