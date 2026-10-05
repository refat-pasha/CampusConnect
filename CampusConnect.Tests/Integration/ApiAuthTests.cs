namespace CampusConnect.Tests.Integration;

using CampusConnect.Infrastructure.Data;
using CampusConnect.Infrastructure.Identity;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net;
using System.Text.Json;
using Xunit;

/// <summary>
/// The API authentication flow, exercised through the real pipeline.
/// <para>
/// The cases that matter are the ones that decide who gets a token. A login endpoint that accepts
/// a wrong password, or issues a token for an inactive account, is a total compromise — and
/// neither failure would be visible to a unit test that mocks Identity.
/// </para>
/// </summary>
public class ApiAuthTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;
    private readonly HttpClient _client;

    public ApiAuthTests(ApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    private async Task<ApplicationUser> SeedUserAsync(string email, string role, bool isActive = true)
    {
        // Roles must exist before a user can be given one.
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
            IsActive = isActive,
            FullName = email.Split('@')[0],
            SecurityStamp = Guid.NewGuid().ToString()
        };

        var result = await users.CreateAsync(user, ApiFactory.TestPassword);

        // A fixture that cannot create its own users makes every other test meaningless, so the
        // failure is surfaced loudly rather than skipped.
        result.Succeeded.Should().BeTrue(
            "the fixture must be able to create a user: {0}",
            string.Join("; ", result.Errors.Select(e => e.Description)));

        await users.AddToRoleAsync(user, role);
        await db.SaveChangesAsync();

        return user;
    }

    [Fact]
    public async Task Login_WithValidCredentials_ShouldReturnAnAccessToken()
    {
        var email = $"valid-{Guid.NewGuid()}@test.local";
        await SeedUserAsync(email, AppRoles.Admin);

        var response = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = ApiFactory.TestPassword
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        body.GetProperty("accessToken").GetString().Should().NotBeNullOrWhiteSpace();
        body.GetProperty("tokenType").GetString().Should().Be("Bearer");
        body.GetProperty("refreshToken").GetString().Should().NotBeNullOrWhiteSpace();
        body.GetProperty("roles").EnumerateArray().Select(r => r.GetString())
            .Should().Contain(AppRoles.Admin);
    }

    [Fact]
    public async Task Login_WithAWrongPassword_ShouldBeRejected()
    {
        var email = $"wrongpw-{Guid.NewGuid()}@test.local";
        await SeedUserAsync(email, AppRoles.Admin);

        var response = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = "NotThePassword!1"
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
    [Fact]
    public async Task Login_ForAnUnknownAccount_ShouldBeIndistinguishableFromAWrongPassword()
    {
        // Both must return 401 with the same message. Differing responses let an attacker
        // enumerate which email addresses have accounts.
        var unknown = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            email = $"nobody-{Guid.NewGuid()}@test.local",
            password = ApiFactory.TestPassword
        });

        var email = $"real-{Guid.NewGuid()}@test.local";
        await SeedUserAsync(email, AppRoles.Admin);

        var wrongPassword = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = "NotThePassword!1"
        });

        unknown.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        wrongPassword.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // Bodies compared, not just statuses: a differing hint is the leak.
        (await unknown.Content.ReadAsStringAsync())
            .Should().Be(await wrongPassword.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Login_ForAnInactiveAccount_ShouldBeRejected()
    {
        // The account exists and the password is correct, but IsActive is false. Issuing a token
        // would let a suspended user keep working.
        var email = $"inactive-{Guid.NewGuid()}@test.local";
        await SeedUserAsync(email, AppRoles.Admin, isActive: false);

        var response = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = ApiFactory.TestPassword
        });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Login_WithMissingFields_ShouldBeRejected()
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "",
            password = ""
        });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Login_WithAMalformedBody_ShouldNotReturnAToken()
    {
        // Proves the model-binding failure path returns a clean error rather than a raw
        // deserialisation exception.
        var response = await _client.PostAsJsonAsync("/api/auth/login", new { unexpected = true });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        (await response.Content.ReadAsStringAsync()).Should().NotContain("accessToken");
    }

    [Fact]
    public async Task Revoke_WithoutAToken_ShouldBeUnauthorized()
    {
        var response = await _client.PostAsync("/api/auth/revoke", content: null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithoutAToken_ShouldBeUnauthorized()
    {
        var response = await _client.GetAsync("/api/students");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ProtectedEndpoint_WithAGarbageToken_ShouldBeUnauthorized()
    {
        // A well-formed but invalid token must not fall through to an authenticated state.
        var client = _factory.CreateClient();

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", "not.a.real.token");

        var response = await client.GetAsync("/api/students");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
