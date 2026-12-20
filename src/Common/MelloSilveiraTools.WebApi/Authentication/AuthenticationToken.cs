namespace MelloSilveiraTools.WebApi.Authentication;

/// <summary>
/// Represents an issued authentication token along with its expiration timestamp.
/// </summary>
/// <param name="value">Serialized JWE token string.</param>
/// <param name="expiresOn">UTC expiration timestamp.</param>
/// <param name="requiresMfa">When <see langword="true"/>, <paramref name="value"/> is a short-lived MFA challenge token that must be exchanged at <c>/api/v1/auth/mfa/verify</c>.</param>
public readonly struct AuthenticationToken(string value, DateTimeOffset expiresOn, bool requiresMfa)
{
    /// <summary>
    /// Initializes a standard (non-MFA-challenge) <see cref="AuthenticationToken"/>.
    /// </summary>
    /// <param name="value">The serialized token value.</param>
    /// <param name="expiresOn">The instant (in UTC offset) at which the token stops being valid.</param>
    public AuthenticationToken(string value, DateTimeOffset expiresOn)
        : this(value, expiresOn, requiresMfa: false)
    {
    }

    /// <summary>
    /// The serialized token value that clients must send on subsequent authenticated requests.
    /// </summary>
    public string Value { get; } = value;

    /// <summary>
    /// The instant (in UTC offset) at which the token stops being valid.
    /// </summary>
    public DateTimeOffset ExpiresOn { get; } = expiresOn;

    /// <summary>
    /// Indicates whether the token is a short-lived MFA challenge token awaiting verification.
    /// </summary>
    public bool RequiresMfa { get; } = requiresMfa;
}
