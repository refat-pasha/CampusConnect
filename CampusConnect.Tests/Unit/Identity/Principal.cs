namespace CampusConnect.Tests.Unit.Identity;

using System.Security.Claims;

/// <summary>Builds test principals so claim construction is not repeated in every test.</summary>
internal static class Principal
{
    public static ClaimsPrincipal For(string userId, params string[] roles)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId),
            new(ClaimTypes.Name, $"{userId}@campusconnect.test"),
            new(ClaimTypes.Email, $"{userId}@campusconnect.test")
        };

        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }
}
