using System.Security.Claims;
using CampusConnect.Application.Interfaces;
using CampusConnect.Domain.Entities.Identity;
using CampusConnect.Infrastructure.Data;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace CampusConnect.Web.Controllers.Api;

/// <summary>
/// API authentication. Issues a short-lived JWT access token plus a rotating, revocable
/// refresh token, against the same Identity store used by the MVC cookie flow.
/// </summary>
[ApiController]
[Route("api/auth")]
[Produces("application/json")]
public class AuthController : ControllerBase
{
    private const string JwtScheme =
        Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme;

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly ITokenService _tokenService;
    private readonly AppDbContext _db;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        ITokenService tokenService,
        AppDbContext db,
        ILogger<AuthController> logger)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _tokenService = tokenService;
        _db = db;
        _logger = logger;
    }

    /// <summary>Exchanges email and password for an access/refresh token pair.</summary>
    // AllowAnonymous is per-action, not on the controller: a class-level attribute would
    // also expose the authenticated /revoke endpoint to anonymous callers.
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(ApiRateLimits.Auth)]
    [ProducesResponseType(typeof(ApiAuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status423Locked)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Login(
        [FromBody] ApiLoginRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return Failure(StatusCodes.Status400BadRequest, "Email and password are required.");
        }

        // Reuses the same Identity pipeline as the cookie login, so lockout, password
        // policy and security-stamp checks cannot drift between the two entry points.
        var result = await _signInManager.PasswordSignInAsync(
            request.Email, request.Password, isPersistent: false, lockoutOnFailure: true);

        if (result.IsLockedOut)
        {
            _logger.LogWarning("Lockout triggered for API login {Email}", request.Email);
            return Failure(
                StatusCodes.Status423Locked,
                "Too many failed attempts. This account is temporarily locked.");
        }

        // Deliberately vague: do not disclose whether the address exists.
        if (!result.Succeeded)
        {
            _logger.LogWarning("Failed API login for {Email}", request.Email);
            return Failure(StatusCodes.Status401Unauthorized, "Invalid email or password.");
        }

        var user = await _userManager.FindByEmailAsync(request.Email);
        if (user is null || !user.IsActive)
        {
            await _signInManager.SignOutAsync();
            return Failure(StatusCodes.Status401Unauthorized, "Invalid email or password.");
        }

        return await IssueTokensAsync(user, cancellationToken);
    }

    /// <summary>
    /// Rotates a refresh token: the presented token is revoked and a new pair issued, so a
    /// stolen refresh token stops working as soon as the legitimate client refreshes.
    /// </summary>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(ApiRateLimits.Auth)]
    [ProducesResponseType(typeof(ApiAuthResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    public async Task<IActionResult> Refresh(
        [FromBody] ApiRefreshTokenRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return Failure(StatusCodes.Status400BadRequest, "A refresh token is required.");
        }

        var hash = _tokenService.HashRefreshToken(request.RefreshToken);

        var stored = await _db.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (stored is null)
        {
            return Failure(
                StatusCodes.Status401Unauthorized, "The refresh token is invalid or has expired.");
        }

        // Reuse detection. A revoked token being presented means either a replay of a token
        // that has already been rotated, or a stolen copy being used after the legitimate
        // client consumed it. Neither can be distinguished, and both warrant the same
        // response: revoke the whole family so the attacker's working token dies too.
        //
        // This is what ReplacedByTokenId was declared for. It was never written, so the
        // documented detection never fired: an attacker could rotate a stolen token and keep
        // refreshing indefinitely while the real user merely re-authenticated.
        if (stored.RevokedAt is not null)
        {
            await RevokeAllForUserAsync(stored.UserId, cancellationToken);

            _logger.LogWarning(
                "Refresh token reuse detected for user {UserId}. All tokens revoked.",
                stored.UserId);

            return Failure(
                StatusCodes.Status401Unauthorized, "The refresh token is invalid or has expired.");
        }

        if (!stored.IsActive)
        {
            return Failure(
                StatusCodes.Status401Unauthorized, "The refresh token is invalid or has expired.");
        }

        var user = await _userManager.FindByIdAsync(stored.UserId.ToString());
        if (user is null || !user.IsActive)
        {
            return Failure(StatusCodes.Status401Unauthorized, "Account is not active.");
        }

        stored.RevokedAt = DateTime.UtcNow;

        // The rotation is recorded in the same unit of work, so the old token's
        // ReplacedByTokenId points at a token that actually exists.
        return await IssueTokensAsync(user, cancellationToken, rotateFrom: stored);
    }

    /// <summary>Revokes every outstanding refresh token for a user.</summary>
    private async Task RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var live = await _db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in live)
        {
            token.RevokedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Revokes every refresh token for the authenticated user (sign-out-all-devices).</summary>
    [HttpPost("revoke")]
    [Authorize(AuthenticationSchemes = JwtScheme)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Revoke(CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();

        var tokens = await _db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ToListAsync(cancellationToken);

        foreach (var token in tokens)
        {
            token.RevokedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation(
            "Revoked {Count} refresh tokens for user {UserId}", tokens.Count, userId);

        return NoContent();
    }

    /// <summary>
    /// Issues an access/refresh pair. When <paramref name="rotateFrom"/> is supplied the old
    /// token's <c>ReplacedByTokenId</c> is linked to the new one, which is what makes reuse of
    /// a retired token detectable on the next refresh.
    /// </summary>
    private async Task<IActionResult> IssueTokensAsync(
        ApplicationUser user,
        CancellationToken cancellationToken,
        RefreshToken? rotateFrom = null)
    {
        var principal = await user.CreateClaimsPrincipalAsync(_userManager);
        var accessToken = _tokenService.CreateAccessToken(principal, out var accessExpiry);

        var (refreshToken, refreshHash) = _tokenService.CreateRefreshToken();
        var refreshExpiry = DateTime.UtcNow.AddDays(7);

        var newToken = new RefreshToken
        {
            UserId = user.Id,
            TokenHash = refreshHash,
            ExpiresAt = refreshExpiry,
            CreatedAtUtc = DateTime.UtcNow,
            CreatedByIp = HttpContext.Connection.RemoteIpAddress?.ToString(),
            UserAgent = Request.Headers.UserAgent.ToString()
        };

        _db.RefreshTokens.Add(newToken);

        if (rotateFrom is not null)
        {
            rotateFrom.ReplacedByTokenId = newToken.Id;
        }

        user.LastLoginAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Issued API tokens for {Email}", user.Email);

        return Ok(new ApiAuthResponse(
            accessToken,
            refreshToken,
            "Bearer",
            accessExpiry,
            user.Id,
            user.Email ?? string.Empty,
            user.FullName,
            principal.FindAll(ClaimTypes.Role)
                .Select(claim => claim.Value)
                .ToArray()));
    }

    /// <summary>
    /// Uniform API failure body: <c>{ success, message }</c>. Explicit rather than
    /// ProblemDetails so every error from this controller has the same shape.
    /// </summary>
    private IActionResult Failure(int statusCode, string message)
        => StatusCode(statusCode, new { success = false, message, errors = Array.Empty<string>() });
}

/// <summary>Helpers for reading the current user from a JWT principal.</summary>
internal static class UserExtensions
{
    /// <summary>
    /// Reads the authenticated user id from claims. The API never accepts a user id in the
    /// request body, so a client cannot act as another user by changing an id.
    /// </summary>
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        var raw = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (Guid.TryParse(raw, out var id))
        {
            return id;
        }

        throw new UnauthorizedAccessException("The token does not identify a user.");
    }
}