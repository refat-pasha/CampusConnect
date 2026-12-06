using CampusConnect.Domain.Common;

namespace CampusConnect.Domain.Entities.Identity;

/// <summary>
/// A server-side refresh token. Access tokens are deliberately short-lived; this record is
/// what allows a session to be revoked server-side, which a stateless JWT alone cannot do.
/// Tokens are stored hashed, so a database leak does not hand out usable sessions.
/// </summary>
public class RefreshToken : SystemEntity
{
    /// <summary>Owning Identity user id (ApplicationUser uses a Guid key).</summary>
    public Guid UserId { get; set; }

    /// <summary>SHA-256 hash of the token value. The raw token is never stored.</summary>
    public string TokenHash { get; set; } = null!;

    public DateTime ExpiresAt { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? RevokedAt { get; set; }

    /// <summary>Set when the token is rotated, so reuse of an old token is detectable.</summary>
    public Guid? ReplacedByTokenId { get; set; }

    /// <summary>Client IP and user agent, for investigating stolen-token use.</summary>
    public string? CreatedByIp { get; set; }

    public string? UserAgent { get; set; }

    public bool IsExpired => DateTime.UtcNow >= ExpiresAt;

    public bool IsRevoked => RevokedAt is not null;

    /// <summary>A token is usable only while it is neither expired nor revoked.</summary>
    public bool IsActive => !IsExpired && !IsRevoked;
}