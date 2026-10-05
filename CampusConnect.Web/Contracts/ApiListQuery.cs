namespace CampusConnect.Web.Contracts;

using CampusConnect.Application.Common;
using CampusConnect.Domain.Common;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Paging, sorting and filter input for API list endpoints.
/// <para>
/// A distinct type from <see cref="ListQuery"/> rather than reusing it directly, because binding
/// that class from the query string would expose its setters wholesale — including
/// <c>PageSizeSafe</c> and <c>Skip</c>, which are derived values a client has no business
/// sending. Every property here is an explicit, documented input.
/// </para>
/// </summary>
public class ApiListQuery
{
    /// <summary>1-based page number. Values below 1 fall back to the first page.</summary>
    [FromQuery(Name = "page")]
    public int PageNumber { get; set; } = 1;

    /// <summary>
    /// Page size. Clamped by <see cref="PagedRequest.PageSizeSafe"/> to a maximum of 200, so a
    /// client asking for a million rows gets a bounded page rather than exhausting memory.
    /// </summary>
    [FromQuery(Name = "size")]
    public int PageSize { get; set; } = 25;

    /// <summary>Free-text search term.</summary>
    [FromQuery(Name = "search")]
    public string? Search { get; set; }

    /// <summary>
    /// Column to order by. Ignored by services that do not recognise it — never compiled into a
    /// query, which is what would make it injectable.
    /// </summary>
    [FromQuery(Name = "sort")]
    public string? SortBy { get; set; }

    /// <summary>"asc" to sort ascending. Anything else means descending.</summary>
    [FromQuery(Name = "dir")]
    public string? Direction { get; set; }

    /// <summary>Optional department filter.</summary>
    [FromQuery(Name = "department")]
    public Guid? DepartmentId { get; set; }

    /// <summary>Restrict to active records when true.</summary>
    [FromQuery(Name = "active")]
    public bool ActiveOnly { get; set; }

    /// <summary>Projects to the application-layer query the services already accept.</summary>
    public ListQuery ToListQuery() => new()
    {
        PageNumber = PageNumber,
        PageSize = PageSize,
        Search = Search,
        SortBy = SortBy,
        SortDirection = Direction?.Equals("asc", StringComparison.OrdinalIgnoreCase) == true
            ? SortDirection.Ascending
            : SortDirection.Descending,
        DepartmentId = DepartmentId,
        ActiveOnly = ActiveOnly
    };
}