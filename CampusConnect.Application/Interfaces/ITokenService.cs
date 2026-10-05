namespace CampusConnect.Application.Interfaces;

/// <summary>Access + refresh token pair returned by the API login and refresh endpoints.</summary>
public sealed record AuthTokens(
    string AccessToken,
    string RefreshToken,
    DateTime AccessTokenExpiresAtUtc,
    DateTime RefreshTokenExpiresAtUtc);

/// <summary>
/// Issues and validates API tokens. Implemented in Infrastructure so the Application layer
/// never references a JWT or cryptographic library.
/// </summary>
public interface ITokenService
{
    /// <summary>Creates a signed access token carrying the user's id, roles and scope claims.</summary>
    string CreateAccessToken(System.Security.Claims.ClaimsPrincipal principal, out DateTime expiresAtUtc);

    /// <summary>Creates an opaque refresh token. Only its hash is persisted.</summary>
    (string Token, string Hash) CreateRefreshToken();

    /// <summary>SHA-256 hash used to store and look up a refresh token.</summary>
    string HashRefreshToken(string token);

    /// <summary>Reads the principal from a validated token, or null when validation fails.</summary>
    System.Security.Claims.ClaimsPrincipal? ValidateToken(string token, out DateTime? expiresAtUtc);
}