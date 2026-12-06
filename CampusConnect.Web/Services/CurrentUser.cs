using System.Security.Claims;
using CampusConnect.Application.Interfaces;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Exceptions;
using Microsoft.AspNetCore.Http;

namespace CampusConnect.Web.Services;

/// <summary>
/// Reads the current identity from HttpContext claims. Ownership decisions in application
/// services come from here rather than from request parameters, so a client cannot ask
/// for another user's data by changing an id in the URL.
/// </summary>
public sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    // Claim type names come from Application so the Identity layer can emit them too.
    public const string StudentIdClaim = AuthClaims.StudentId;
    public const string TeacherIdClaim = AuthClaims.TeacherId;
    public const string DepartmentIdClaim = AuthClaims.DepartmentId;

    private ClaimsPrincipal? Principal => httpContextAccessor.HttpContext?.User;

    public Guid? UserId => ParseGuid(ClaimTypes.NameIdentifier) ?? ParseGuid("sub");

    public string? UserName => Principal?.Identity?.Name;

    public string? Email => FindFirst(ClaimTypes.Email);

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated ?? false;

    public IReadOnlyCollection<string> Roles
    {
        get
        {
            var principal = Principal;
            if (principal is null)
            {
                return [];
            }

            return principal.FindAll(ClaimTypes.Role)
                .Select(claim => claim.Value)
                .Distinct()
                .ToArray();
        }
    }

    public Guid? StudentId => ParseGuid(StudentIdClaim);

    public Guid? TeacherId => ParseGuid(TeacherIdClaim);

    public Guid? DepartmentId => ParseGuid(DepartmentIdClaim);

    public bool IsInRole(string role)
        => Principal?.IsInRole(role) ?? false;

    public Guid GetRequiredUserId()
        => UserId ?? throw new EntityNotFoundException(
            "An authenticated user is required for this operation.",
            Error.Forbidden("unauthenticated", "An authenticated user is required for this operation."));

    private string? FindFirst(string claimType) => Principal?.FindFirst(claimType)?.Value;

    private Guid? ParseGuid(string claimType)
    {
        var value = FindFirst(claimType);
        return Guid.TryParse(value, out var parsed) ? parsed : null;
    }
}