namespace CampusConnect.Domain.Common;

/// <summary>Standard paging, sorting and filtering input for list queries.</summary>
public class PagedRequest
{
    private const int MaxPageSize = 200;

    public int PageNumber { get; set; } = 1;

    public int PageSize { get; set; } = 25;

    /// <summary>Property name to order by. Implementations must whitelist allowed columns.</summary>
    public string? SortBy { get; set; }

    public SortDirection SortDirection { get; set; } = SortDirection.Descending;

    /// <summary>Free-text search term, if the endpoint supports it.</summary>
    public string? Search { get; set; }

    public int PageNumberSafe => PageNumber < 1 ? 1 : PageNumber;

    public int PageSizeSafe => PageSize switch
    {
        < 1 => 25,
        > MaxPageSize => MaxPageSize,
        _ => PageSize
    };

    public int Skip => (PageNumberSafe - 1) * PageSizeSafe;
}

public enum SortDirection
{
    Ascending = 0,
    Descending = 1
}