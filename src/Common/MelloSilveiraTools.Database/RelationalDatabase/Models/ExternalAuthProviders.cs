namespace MelloSilveiraTools.Database.RelationalDatabase.Models;

/// <summary>
/// Canonical external OAuth/OIDC provider names permitted by the <c>ck_user_external_logins_provider</c> constraint
/// on the <c>user_external_logins</c> table.
/// </summary>
public static class ExternalAuthProviders
{
    /// <summary>
    /// Google OAuth/OIDC identity provider.
    /// </summary>
    public const string Google = "google";

    /// <summary>
    /// Microsoft Outlook/Entra OAuth/OIDC identity provider.
    /// </summary>
    public const string Outlook = "outlook";

    /// <summary>
    /// Sign in with Apple OAuth/OIDC identity provider.
    /// </summary>
    public const string Apple = "apple";

    /// <summary>
    /// LinkedIn OAuth/OIDC identity provider.
    /// </summary>
    public const string Linkedin = "linkedin";

    /// <summary>
    /// ORCID OAuth/OIDC identity provider.
    /// </summary>
    public const string Orcid = "orcid";
}
