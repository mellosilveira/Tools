namespace MelloSilveiraTools.WebApi.Authentication;

/// <summary>
/// Canonical ASP.NET Core authorization policy names shared across Web API hosts, controllers, and minimal APIs.
/// </summary>
public static class AuthorizationPolicies
{
    /// <summary>
    /// Policy requiring an authenticated user whose live database record has <c>is_superuser = TRUE</c>.
    /// </summary>
    public const string SuperuserOnly = "SuperuserOnly";

    /// <summary>
    /// Policy requiring an active membership in the current company tenant context (or superuser).
    /// </summary>
    public const string CompanyMember = "CompanyMember";

    /// <summary>
    /// Policy requiring company administrator privileges (<c>admin</c>, <c>socio</c>, or superuser).
    /// </summary>
    public const string CompanyAdmin = "CompanyAdmin";

    /// <summary>
    /// Policy requiring an internal staff membership (any active role except <c>cliente</c>, or superuser).
    /// </summary>
    public const string CompanyStaff = "CompanyStaff";

    /// <summary>
    /// Policy granting access to the client portal (<c>cliente</c> role or superuser).
    /// </summary>
    public const string ClientPortal = "ClientPortal";

    /// <summary>
    /// Policy requiring financial access privileges (<c>admin</c>, <c>socio</c>, <c>financeiro</c>, or superuser).
    /// </summary>
    public const string FinanceAccess = "FinanceAccess";
}
