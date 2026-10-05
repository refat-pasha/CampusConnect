namespace CampusConnect.Application.Options;

/// <summary>
/// JWT bearer settings for the REST API. Bound from configuration; the signing key is
/// supplied by an environment variable or user secret and is never committed.
/// </summary>
public sealed class JwtOptions
{
    public const string SectionName = "Jwt";

    public string Issuer { get; set; } = "CampusConnect";

    public string Audience { get; set; } = "CampusConnect.Api";

    /// <summary>
    /// Symmetric signing key. Must be at least 32 characters for HS256. Required in
    /// production; in development a random key is generated per process if absent.
    /// </summary>
    public string? SigningKey { get; set; }

    /// <summary>Short access-token lifetime; a stolen token expires quickly.</summary>
    public int AccessTokenMinutes { get; set; } = 15;

    /// <summary>Refresh-token lifetime; sessions are revoked server-side before this ends.</summary>
    public int RefreshTokenDays { get; set; } = 7;

    /// <summary>Minimum acceptable signing-key length in characters.</summary>
    public const int MinimumKeyLength = 32;

    public TimeSpan AccessTokenLifetime => TimeSpan.FromMinutes(AccessTokenMinutes);

    public TimeSpan RefreshTokenLifetime => TimeSpan.FromDays(RefreshTokenDays);

    /// <summary>
    /// Returns the configured key, or a generated development key when none is set.
    /// Production must always configure a real key, which is enforced at startup.
    /// </summary>
    public string ResolveSigningKey()
    {
        if (!string.IsNullOrWhiteSpace(SigningKey))
        {
            return SigningKey;
        }

        // Development only: a random per-process key. Tokens do not survive a restart,
        // which is the correct trade-off versus shipping a hardcoded default secret.
        return Convert.ToBase64String(
            System.Security.Cryptography.RandomNumberGenerator.GetBytes(64));
    }
}