using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Options;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace CampusConnect.Infrastructure.Identity;

/// <summary>
/// Issues and validates JWTs with a symmetric HS256 key. Refresh tokens are opaque random
/// values whose SHA-256 hash is what gets stored, so a database leak cannot be replayed.
/// </summary>
public sealed class JwtTokenService : ITokenService
{
    private readonly JwtOptions _options;
    private readonly SigningCredentials _credentials;

    public JwtTokenService(IOptions<JwtOptions> options)
    {
        _options = options.Value;

        var keyBytes = Encoding.UTF8.GetBytes(_options.ResolveSigningKey());

        if (keyBytes.Length < JwtOptions.MinimumKeyLength)
        {
            throw new InvalidOperationException(
                $"JWT signing key must be at least {JwtOptions.MinimumKeyLength} characters.");
        }

        _credentials = new SigningCredentials(
            new SymmetricSecurityKey(keyBytes),
            SecurityAlgorithms.HmacSha256);
    }

    public string CreateAccessToken(ClaimsPrincipal principal, out DateTime expiresAtUtc)
    {
        var now = DateTime.UtcNow;
        expiresAtUtc = now.Add(_options.AccessTokenLifetime);

        var token = new JwtSecurityToken(
            issuer: _options.Issuer,
            audience: _options.Audience,
            claims: principal.Claims,
            notBefore: now,
            expires: expiresAtUtc,
            signingCredentials: _credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public (string Token, string Hash) CreateRefreshToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(64);
        var token = Convert.ToBase64String(bytes);

        return (token, HashRefreshToken(token));
    }

    public string HashRefreshToken(string token)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public ClaimsPrincipal? ValidateToken(string token, out DateTime? expiresAtUtc)
    {
        var parameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = _options.Issuer,
            ValidateAudience = true,
            ValidAudience = _options.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = _credentials.Key,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),

            // The API authenticates with a bearer token, not a cookie, so no inbound
            // identity is trusted automatically.
            NameClaimType = ClaimTypes.Name,
            RoleClaimType = ClaimTypes.Role
        };

        try
        {
            // ValidateToken returns ClaimsPrincipal and hands back the raw token,
            // which is the validated JwtSecurityToken carrying ValidTo.
            var principal = new JwtSecurityTokenHandler()
                .ValidateToken(token, parameters, out var securityToken);

            if (principal.Identity is not ClaimsIdentity identity || !identity.IsAuthenticated)
            {
                expiresAtUtc = null;
                return null;
            }

            expiresAtUtc = securityToken.ValidTo;
            return new ClaimsPrincipal(principal);
        }
        catch (SecurityTokenException)
        {
            // An invalid or expired token is an expected outcome, not an exceptional one.
            expiresAtUtc = null;
            return null;
        }
    }
}