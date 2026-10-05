using System.Security.Claims;
using CampusConnect.Application.Interfaces;
using CampusConnect.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace CampusConnect.Web.Auth;

/// <summary>
/// Adds the CampusConnect scope claims (student_id, teacher_id, department_id) to every
/// signed-in principal.
/// </summary>
/// <remarks>
/// This exists because <c>PasswordSignInAsync</c> builds its own principal internally, so
/// a custom <c>CreateClaimsPrincipalAsync</c> on the user entity is never called by the
/// cookie flow. Claims transformation runs for both the cookie and the JWT schemes, which
/// makes ownership resolvable from claims on every request without a database round trip.
/// It is idempotent, so it is safe if the claims are already present.
/// </remarks>
public sealed class ScopeClaimsTransformation(UserManager<ApplicationUser> userManager)
    : IClaimsTransformation
{
    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        if (principal.Identity?.IsAuthenticated != true)
        {
            return principal;
        }

        // Already enriched, or the caller is not a CampusConnect user.
        if (principal.HasClaim(c => c.Type == AuthClaims.StudentId) &&
            principal.HasClaim(c => c.Type == AuthClaims.TeacherId) &&
            principal.HasClaim(c => c.Type == AuthClaims.DepartmentId))
        {
            return principal;
        }

        var rawId = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;

        if (!Guid.TryParse(rawId, out var userId))
        {
            return principal;
        }

        var user = await userManager.FindByIdAsync(userId.ToString());

        if (user is null)
        {
            return principal;
        }

        var identity = (ClaimsIdentity)principal.Identity;

        void AddIfMissing(string type, Guid? value)
        {
            if (value is { } id && !principal.HasClaim(c => c.Type == type))
            {
                identity.AddClaim(new Claim(type, id.ToString()));
            }
        }

        AddIfMissing(AuthClaims.StudentId, user.StudentId);
        AddIfMissing(AuthClaims.TeacherId, user.TeacherId);
        AddIfMissing(AuthClaims.DepartmentId, user.DepartmentId);

        return principal;
    }
}