using System.Security.Claims;
using CampusConnect.Application.Interfaces;
using Microsoft.AspNetCore.Identity;

namespace CampusConnect.Infrastructure.Identity;

/// <summary>
/// The login record. Deliberately separate from the Student and Teacher academic records
/// in the Domain layer, so a password reset never touches academic data and the Domain
/// project stays free of an Identity dependency.
/// </summary>
/// <remarks>
/// The key is a Guid (rather than Identity's default string) so user ids join naturally
/// against every other entity in the system, and Guid v7 ids keep index inserts ordered.
/// </remarks>
public class ApplicationUser : IdentityUser<Guid>
{
    public string FullName { get; set; } = string.Empty;

    public string? AvatarPath { get; set; }

    public DateTime? LastLoginAt { get; set; }

    /// <summary>
    /// Set on seeded demo accounts. Blocks their deletion by non-SuperAdmins so the
    /// reviewer's login cannot be accidentally removed.
    /// </summary>
    public bool IsDemoAccount { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Linked academic record ids. Set once the Student and Teacher entities exist, so
    /// ownership is resolved from claims instead of from request parameters.
    /// </summary>
    public Guid? StudentId { get; set; }

    public Guid? TeacherId { get; set; }

    /// <summary>Department this user administers; scopes DepartmentAdmin queries.</summary>
    public Guid? DepartmentId { get; set; }

    /// <summary>
    /// Builds the claims principal for this user. Academic and department ids become
    /// first-class claims, so services never re-query the database to resolve ownership.
    /// </summary>
    public async Task<ClaimsPrincipal> CreateClaimsPrincipalAsync(
        UserManager<ApplicationUser> userManager)
    {
        var roles = await userManager.GetRolesAsync(this);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, Id.ToString()),
            new(ClaimTypes.Name, UserName ?? Email ?? Id.ToString()),
            new(ClaimTypes.Email, Email ?? string.Empty),
            new(ClaimTypes.GivenName, FullName),

            // "jti" lets the API reject a token after logout or a password change.
            new(AuthClaims.TokenId, Guid.NewGuid().ToString("N"))
        };

        if (StudentId is not null)
        {
            claims.Add(new Claim(AuthClaims.StudentId, StudentId.Value.ToString()));
        }

        if (TeacherId is not null)
        {
            claims.Add(new Claim(AuthClaims.TeacherId, TeacherId.Value.ToString()));
        }

        if (DepartmentId is not null)
        {
            claims.Add(new Claim(AuthClaims.DepartmentId, DepartmentId.Value.ToString()));
        }

        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "Cookies"));
    }
}