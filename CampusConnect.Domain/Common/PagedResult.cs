namespace CampusConnect.Domain.Common;

/// <summary>One page of results plus the metadata needed to render pagination.</summary>
public sealed class PagedResult<T>
{
    public IReadOnlyList<T> Items { get; init; } = [];

    public int TotalCount { get; init; }

    public int PageNumber { get; init; } = 1;

    public int PageSize { get; init; } = 25;

    public int TotalPages => PageSize <= 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public bool HasPrevious => PageNumber > 1;

    public bool HasNext => PageNumber < TotalPages;

    public static PagedResult<T> Empty(int pageNumber = 1, int pageSize = 25) => new()
    {
        Items = [],
        TotalCount = 0,
        PageNumber = pageNumber,
        PageSize = pageSize
    };

    public static PagedResult<T> From(IReadOnlyList<T> items, int totalCount, PagedRequest request) => new()
    {
        Items = items,
        TotalCount = totalCount,
        PageNumber = request.PageNumberSafe,
        PageSize = request.PageSizeSafe
    };
}