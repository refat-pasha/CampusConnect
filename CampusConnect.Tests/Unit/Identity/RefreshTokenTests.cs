namespace CampusConnect.Tests.Unit.Identity;

using CampusConnect.Domain.Entities.Identity;
using FluentAssertions;
using Xunit;

/// <summary>
/// Verifies the refresh-token lifecycle rules that make server-side revocation possible.
/// </summary>
public class RefreshTokenTests
{
    private static RefreshToken CreateToken(
        DateTime? expiresAt = null,
        DateTime? revokedAt = null) => new()
    {
        UserId = Guid.NewGuid(),
        TokenHash = "ABCDEF0123456789",
        ExpiresAt = expiresAt ?? DateTime.UtcNow.AddDays(7),
        CreatedAtUtc = DateTime.UtcNow,
        RevokedAt = revokedAt
    };

    [Fact]
    public void NewToken_ShouldBeActive()
    {
        var token = CreateToken();

        token.IsActive.Should().BeTrue();
        token.IsExpired.Should().BeFalse();
        token.IsRevoked.Should().BeFalse();
    }

    [Fact]
    public void RevokedToken_ShouldNotBeActive()
    {
        var token = CreateToken(revokedAt: DateTime.UtcNow);

        token.IsRevoked.Should().BeTrue();
        token.IsActive.Should().BeFalse();
    }

    [Fact]
    public void ExpiredToken_ShouldNotBeActive()
    {
        var token = CreateToken(expiresAt: DateTime.UtcNow.AddMinutes(-1));

        token.IsExpired.Should().BeTrue();
        token.IsActive.Should().BeFalse();
    }

    [Fact]
    public void RevokedAndExpiredToken_ShouldNotBeActive()
    {
        var token = CreateToken(expiresAt: DateTime.UtcNow.AddDays(-1), revokedAt: DateTime.UtcNow);

        token.IsExpired.Should().BeTrue();
        token.IsRevoked.Should().BeTrue();
        token.IsActive.Should().BeFalse();
    }

    [Fact]
    public void Rotation_ShouldLinkReplacementToken()
    {
        var original = CreateToken();
        var replacement = CreateToken();

        original.RevokedAt = DateTime.UtcNow;
        original.ReplacedByTokenId = replacement.Id;

        // The link is what makes reuse of a rotated token detectable during investigation.
        original.IsActive.Should().BeFalse();
        original.ReplacedByTokenId.Should().Be(replacement.Id);
    }
}
