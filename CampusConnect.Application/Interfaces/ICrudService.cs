using CampusConnect.Application.Common;
using CampusConnect.Domain.Common;

namespace CampusConnect.Application.Interfaces;

/// <summary>
/// Non-generic view of a CRUD use case, so controllers and consumers can depend on the
/// capability rather than on a specific entity's service type.
/// </summary>
public interface ICrudService<TDto, in TFormDto>
{
    Task<PagedResult<TDto>> GetPagedAsync(ListQuery filter, CancellationToken cancellationToken = default);

    Task<TDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Result<TDto>> CreateAsync(TFormDto form, CancellationToken cancellationToken = default);

    Task<Result<TDto>> UpdateAsync(Guid id, TFormDto form, CancellationToken cancellationToken = default);

    /// <summary>Soft deletes the record; business history is preserved.</summary>
    Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}