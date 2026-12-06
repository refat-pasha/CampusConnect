using CampusConnect.Application.Common;
using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Domain.Common;

namespace CampusConnect.Web.ViewModels.Academics;

/// <summary>
/// Shared list-page state: the rows plus the metadata the pagination partial needs.
/// Keeping paging in one place means every list screen renders identically.
/// </summary>
public abstract class ListViewModelBase
{
    public string Search { get; set; } = string.Empty;

    public bool ActiveOnly { get; set; }

    public int PageNumber { get; set; } = 1;

    public int TotalPages { get; set; }

    public int TotalCount { get; set; }
}

public class DepartmentListViewModel : ListViewModelBase
{
    public IReadOnlyList<DepartmentDto> Items { get; init; } = [];
}

public class DepartmentFormViewModel
{
    public Guid? Id { get; set; }

    public string Code { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string? Description { get; set; }

    public string? FacultyName { get; set; }

    public bool IsActive { get; set; } = true;

    public DepartmentFormDto ToFormDto() => new()
    {
        Code = Code,
        Name = Name,
        Description = Description,
        FacultyName = FacultyName,
        IsActive = IsActive
    };
}