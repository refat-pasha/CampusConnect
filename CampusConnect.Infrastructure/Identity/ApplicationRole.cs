using Microsoft.AspNetCore.Identity;

namespace CampusConnect.Infrastructure.Identity;

/// <summary>
/// CampusConnect role. Uses a Guid key to match <see cref="ApplicationUser"/>, so role ids
/// join cleanly against the rest of the schema instead of being opaque strings.
/// </summary>
public class ApplicationRole : IdentityRole<Guid>
{
    public ApplicationRole()
    {
    }

    public ApplicationRole(string roleName) : base(roleName)
    {
    }
}