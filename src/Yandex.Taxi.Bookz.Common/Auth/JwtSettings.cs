namespace Yandex.Taxi.Bookz.Common.Auth;

/// <summary>
/// Symmetric-key JWT settings shared by the services that issue (Identity) and validate
/// (Books) access tokens, plus the web frontend that forwards them. Bound from the "Jwt" config section.
/// </summary>
public sealed class JwtSettings
{
    public string SecretKey { get; set; } = string.Empty;

    public string Issuer { get; set; } = string.Empty;

    public string Audience { get; set; } = string.Empty;

    /// <summary>Access-token lifetime in minutes.</summary>
    public int ExpiresInMinutes { get; set; } = 480;
}
