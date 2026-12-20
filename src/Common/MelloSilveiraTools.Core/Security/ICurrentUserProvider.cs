namespace MelloSilveiraTools.Core.Security;

/// <summary>
/// Manages and resolves the authenticated user identifier and superuser privilege for the current
/// asynchronous execution flow across cross-cutting isolation boundaries (such as PostgreSQL Row-Level Security,
/// pipeline progress channels, and administrative commands).
/// </summary>
public interface ICurrentUserProvider
{
    /// <summary>
    /// Returns the authenticated user's database identifier for the current asynchronous execution flow,
    /// or <see langword="null"/> when executing outside an authenticated user context.
    /// </summary>
    /// <returns>The current user identifier, or <see langword="null"/> if unavailable.</returns>
    long? GetCurrentUserId();

    /// <summary>
    /// Returns whether the current asynchronous execution flow is operating under superuser privileges.
    /// </summary>
    /// <returns><see langword="true"/> when executing as a superuser; otherwise <see langword="false"/>.</returns>
    bool IsSuperuser();

    /// <summary>
    /// Returns the active tenant company identifier for the current asynchronous execution flow,
    /// or <see langword="null"/> when no company context is selected.
    /// </summary>
    /// <returns>The current company identifier, or <see langword="null"/> if unavailable.</returns>
    long? GetCurrentCompanyId() => null;

    /// <summary>
    /// Returns the authenticated user's role within the active tenant company for the current asynchronous
    /// execution flow, or <see langword="null"/> when no company role is active.
    /// </summary>
    /// <returns>The current company role name, or <see langword="null"/> if unavailable.</returns>
    string? GetCurrentCompanyRole() => null;

    /// <summary>
    /// Establishes a user and superuser privilege scope for the current asynchronous execution flow
    /// until the returned <see cref="IDisposable"/> is disposed.
    /// </summary>
    /// <param name="userId">Authenticated user identifier, or <see langword="null"/> to clear the active user scope.</param>
    /// <param name="isSuperuser">Whether the active scope carries superuser privileges.</param>
    /// <returns>An <see cref="IDisposable"/> handle that restores the previous scope upon disposal.</returns>
    IDisposable BeginScope(long? userId, bool isSuperuser = false);

    /// <summary>
    /// Establishes a user, superuser privilege, and tenant company scope for the current asynchronous execution flow
    /// until the returned <see cref="IDisposable"/> is disposed.
    /// </summary>
    /// <param name="userId">Authenticated user identifier, or <see langword="null"/> to clear the active user scope.</param>
    /// <param name="isSuperuser">Whether the active scope carries superuser privileges.</param>
    /// <param name="companyId">Active tenant company identifier, or <see langword="null"/> to clear the company scope.</param>
    /// <param name="companyRole">Optional role held by the user within <paramref name="companyId"/>.</param>
    /// <returns>An <see cref="IDisposable"/> handle that restores the previous scope upon disposal.</returns>
    IDisposable BeginScope(long? userId, bool isSuperuser, long? companyId, string? companyRole = null)
        => BeginScope(userId, isSuperuser);
}
