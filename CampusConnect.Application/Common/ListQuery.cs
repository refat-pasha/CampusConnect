using CampusConnect.Domain.Common;

namespace CampusConnect.Application.Common;

/// <summary>Filter + paging input accepted by every list endpoint.</summary>
public class ListQuery : PagedRequest
{
    // Search is inherited from PagedRequest rather than redeclared. The two were identical
    // string? properties, and the redeclaration only produced a CS0108 "hides inherited
    // member" warning while making it look as though the two could differ.

    /// <summary>Optional department filter, honoured by academic list screens.</summary>
    public Guid? DepartmentId { get; set; }

    /// <summary>Optional "active only" toggle used by the admin tables.</summary>
    public bool ActiveOnly { get; set; }
}