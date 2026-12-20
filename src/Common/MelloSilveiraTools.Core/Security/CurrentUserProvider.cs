namespace MelloSilveiraTools.Core.Security;

/// <summary>
/// Default <see cref="ICurrentUserProvider"/> backed by an instance-scoped <see cref="AsyncLocal{T}"/> slot so
/// user and superuser context flows automatically across asynchronous continuations,
/// <see cref="Task.Run(Action)"/>, and background TPL Dataflow stages without static global state.
/// Registered as Singleton in DI; safe for concurrent use across threads and requests.
/// </summary>
public sealed class CurrentUserProvider : ICurrentUserProvider
{
    private readonly AsyncLocal<UserScope> _current = new();

    /// <inheritdoc/>
    public long? GetCurrentUserId() => _current.Value.UserId;

    /// <inheritdoc/>
    public bool IsSuperuser() => _current.Value.IsSuperuser;

    /// <inheritdoc/>
    public long? GetCurrentCompanyId() => _current.Value.CompanyId;

    /// <inheritdoc/>
    public string? GetCurrentCompanyRole() => _current.Value.CompanyRole;

    /// <inheritdoc/>
    public IDisposable BeginScope(long? userId, bool isSuperuser = false)
        => BeginScope(userId, isSuperuser, companyId: null, companyRole: null);

    /// <inheritdoc/>
    public IDisposable BeginScope(long? userId, bool isSuperuser, long? companyId, string? companyRole = null)
    {
        UserScope previous = _current.Value;
        _current.Value = new UserScope(userId, isSuperuser, companyId, companyRole);
        return new ScopeHandle(_current, previous);
    }

    private readonly record struct UserScope(long? UserId, bool IsSuperuser, long? CompanyId, string? CompanyRole);

    private sealed class ScopeHandle(AsyncLocal<UserScope> slot, UserScope previous) : IDisposable
    {
        private bool _disposed;

        public void Dispose()
        {
            if (_disposed)
                return;

            _disposed = true;
            slot.Value = previous;
        }
    }
}
