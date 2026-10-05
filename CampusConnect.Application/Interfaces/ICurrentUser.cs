namespace CampusConnect.Application.Interfaces;

/// <summary>
/// Ambient information about the current request, resolved from the claims principal.
/// Services use this to resolve ownership instead of trusting client-supplied ids.
/// </summary>
public interface ICurrentUser
{
    Guid? UserId { get; }

    string? UserName { get; }

    string? Email { get; }

    bool IsAuthenticated { get; }

    IReadOnlyCollection<string> Roles { get; }

    Guid? StudentId { get; }

    Guid? TeacherId { get; }

    Guid? DepartmentId { get; }

    bool IsInRole(string role);

    /// <summary>
    /// Returns the current user id, or throws when the request is anonymous.
    /// Used by services that must not operate without an actor.
    /// </summary>
    Guid GetRequiredUserId();
}