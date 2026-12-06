namespace CampusConnect.Application.Interfaces;

/// <summary>Request body for the API login endpoint.</summary>
public sealed class ApiLoginRequest
{
    /// <summary>Email address of the account.</summary>
    public string Email { get; init; } = string.Empty;

    /// <summary>Plain-text password, transmitted only over HTTPS.</summary>
    public string Password { get; init; } = string.Empty;
}

/// <summary>Request body for exchanging a refresh token for a new token pair.</summary>
public sealed class ApiRefreshTokenRequest
{
    public string RefreshToken { get; init; } = string.Empty;
}

/// <summary>Response returned by API login and refresh.</summary>
public sealed record ApiAuthResponse(
    string AccessToken,
    string RefreshToken,
    string TokenType,
    DateTime ExpiresAtUtc,
    Guid UserId,
    string Email,
    string FullName,
    IReadOnlyList<string> Roles);