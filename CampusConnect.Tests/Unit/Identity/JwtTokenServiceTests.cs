namespace CampusConnect.Tests.Unit.Identity;

using CampusConnect.Application.Options;
using CampusConnect.Infrastructure.Identity;
using FluentAssertions;
using Microsoft.Extensions.Options;
using Xunit;

public class JwtTokenServiceTests
{
    /// <summary>A key long enough for HS256, unique per test run.</summary>
    private static JwtTokenService CreateService(string? signingKey = null)
    {
        var options = Options.Create(new JwtOptions
        {
            Issuer = "CampusConnect.Tests",
            Audience = "CampusConnect.Tests.Api",
            SigningKey = signingKey ?? "unit-test-signing-key-that-is-long-enough-32",
            AccessTokenMinutes = 15,
            RefreshTokenDays = 7
        });

        return new JwtTokenService(options);
    }

    [Fact]
    public void CreateAccessToken_ShouldProduceTokenWithExpiry()
    {
        var service = CreateService();
        var principal = Principal.For("user-1", AppRoles.Student);

        var token = service.CreateAccessToken(principal, out var expiresAt);

        token.Should().NotBeNullOrWhiteSpace();
        expiresAt.Should().BeAfter(DateTime.UtcNow);
        expiresAt.Should().BeBefore(DateTime.UtcNow.AddMinutes(16));
    }

    [Fact]
    public void ValidateToken_ShouldRoundTripThePrincipal()
    {
        var service = CreateService();
        var principal = Principal.For("user-1", AppRoles.Teacher, AppRoles.Admin);

        var token = service.CreateAccessToken(principal, out _);
        var validated = service.ValidateToken(token, out var expiresAt);

        validated.Should().NotBeNull();
        validated!.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)!.Value
            .Should().Be("user-1");
        validated.FindAll(System.Security.Claims.ClaimTypes.Role)
            .Select(c => c.Value).Should().Contain([AppRoles.Teacher, AppRoles.Admin]);
        expiresAt.Should().NotBeNull();
    }

    [Fact]
    public void ValidateToken_WithDifferentKey_ShouldReject()
    {
        var issuer = CreateService("issuer-signing-key-that-is-long-enough-32");
        var other = CreateService("attacker-signing-key-that-is-long-enough-32");

        var token = issuer.CreateAccessToken(Principal.For("user-1", AppRoles.Admin), out _);

        // A token signed with a different key must never validate.
        other.ValidateToken(token, out _).Should().BeNull();
    }

    [Fact]
    public void ValidateToken_WithWrongAudience_ShouldReject()
    {
        var issuer = CreateService();
        var otherKeyIssuer = CreateService();
        var otherAudience = Options.Create(new JwtOptions
        {
            Issuer = "CampusConnect.Tests",
            Audience = "Someone.Else",
            SigningKey = "unit-test-signing-key-that-is-long-enough-32"
        });

        var token = new JwtTokenService(otherAudience)
            .CreateAccessToken(Principal.For("user-1", AppRoles.Admin), out _);

        issuer.ValidateToken(token, out _).Should().BeNull();
        GC.KeepAlive(otherKeyIssuer);
    }

    [Fact]
    public void CreateRefreshToken_ShouldReturnTokenAndMatchingHash()
    {
        var service = CreateService();

        var (token, hash) = service.CreateRefreshToken();

        token.Should().NotBeNullOrWhiteSpace();

        // The stored hash must match the raw token, or refresh lookups would always fail.
        service.HashRefreshToken(token).Should().Be(hash);
    }

    [Fact]
    public void CreateRefreshToken_ShouldProduceDifferentValuesEachTime()
    {
        var service = CreateService();

        var first = service.CreateRefreshToken();
        var second = service.CreateRefreshToken();

        first.Token.Should().NotBe(second.Token);
        first.Hash.Should().NotBe(second.Hash);
    }

    [Fact]
    public void HashRefreshToken_ShouldBeDeterministic()
    {
        var service = CreateService();

        service.HashRefreshToken("abc123").Should().Be(service.HashRefreshToken("abc123"));
        service.HashRefreshToken("abc123").Should().NotBe(service.HashRefreshToken("abc124"));
    }

    [Fact]
    public void Constructor_WithTooShortKey_ShouldThrow()
    {
        var options = Options.Create(new JwtOptions { SigningKey = "too-short" });

        // Failing fast beats silently signing with a weak key.
        var action = () => new JwtTokenService(options);

        action.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void ResolveSigningKey_WhenNotConfigured_ShouldReturnRandomKey()
    {
        var options = new JwtOptions { SigningKey = null };

        var first = options.ResolveSigningKey();
        var second = new JwtOptions { SigningKey = null }.ResolveSigningKey();

        // No hardcoded default secret: two runs must not share a key.
        first.Should().NotBeNullOrWhiteSpace();
        first.Should().NotBe(second);
    }
}
