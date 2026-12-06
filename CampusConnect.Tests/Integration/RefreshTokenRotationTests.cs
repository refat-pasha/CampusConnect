namespace CampusConnect.Tests.Integration;

using CampusConnect.Infrastructure.Data;
using CampusConnect.Infrastructure.Identity;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Xunit;

/// <summary>
/// Regression tests for refresh-token rotation and reuse detection.
/// <para>
/// A refresh token is the long-lived half of a session, so the interesting cases are the ones
/// where a token appears twice. Rotation on its own revokes the presented token; without reuse
/// detection that merely tells the legitimate client to sign in again while the thief keeps
/// refreshing a copy that still works.
/// </para>
/// </summary>
public class RefreshTokenRotationTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public RefreshTokenRotationTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<string> SeedUserAsync(string email)
    {
        await _factory.SeedRolesAsync();

        using var scope = _factory.Services.CreateScope();

        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            NormalizedUserName = email.ToUpperInvariant(),
            EmailConfirmed = true,
            IsActive = true,
            FullName = "Rotation Test",
            SecurityStamp = Guid.NewGuid().ToString()
        };

        var created = await users.CreateAsync(user, ApiFactory.TestPassword);

        created.Succeeded.Should().BeTrue(
            "the fixture must be able to create a user: {0}",
            string.Join("; ", created.Errors.Select(e => e.Description)));

        await users.AddToRoleAsync(user, AppRoles.Admin);
        await db.SaveChangesAsync();

        return email;
    }

    private async Task<string> LoginAndGetRefreshTokenAsync(string email)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = ApiFactory.TestPassword
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        return body.GetProperty("refreshToken").GetString()!;
    }

    [Fact]
    public async Task Refreshing_ShouldRotateTheToken()
    {
        var email = await SeedUserAsync($"rotate-{Guid.NewGuid()}@test.local");

        var original = await LoginAndGetRefreshTokenAsync(email);

        var response = await _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = original });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var rotated = body.GetProperty("refreshToken").GetString();

        rotated.Should().NotBeNullOrWhiteSpace();
        rotated.Should().NotBe(original, "a refresh must issue a new token, not replay the old one");
    }

    [Fact]
    public async Task ReplayingARotatedToken_ShouldRevokeTheWholeFamily()
    {
        var email = await SeedUserAsync($"reuse-{Guid.NewGuid()}@test.local");

        var original = await LoginAndGetRefreshTokenAsync(email);

        // First refresh rotates original -> rotated.
        var first = await _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = original });
        first.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await first.Content.ReadFromJsonAsync<JsonElement>();
        var rotated = body.GetProperty("refreshToken").GetString()!;

        // Replaying the retired token is the reuse signal.
        var replay = await _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = original });
        replay.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // The token that replay would have protected must be dead too, otherwise detection
        // costs nothing to the attacker.
        var afterReuse = await _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = rotated });
        afterReuse.StatusCode.Should().Be(
            HttpStatusCode.Unauthorized,
            "reuse detection must revoke the live token as well, not just refuse the replay");
    }

    [Fact]
    public async Task Rotation_ShouldRecordTheReplacementLink()
    {
        var email = await SeedUserAsync($"link-{Guid.NewGuid()}@test.local");

        var original = await LoginAndGetRefreshTokenAsync(email);

        await _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = original });

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Email == email);

        var tokens = await db.RefreshTokens
            .AsNoTracking()
            .Where(t => t.UserId == user.Id)
            .ToListAsync();

        tokens.Should().HaveCount(2, "login plus one rotation");

        var retired = tokens.Single(t => t.RevokedAt is not null);

        // This is the field that was declared for reuse detection and never written, which is
        // why the detection could not work.
        retired.ReplacedByTokenId.Should().NotBeNull(
            "a rotated token must point at its replacement");
    }
}
