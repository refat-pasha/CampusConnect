using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Entities.Academics;

namespace CampusConnect.Application.Interfaces.Repositories;

/// <summary>
/// Program-specific read queries. Declared in Application (implemented in Infrastructure)
/// so related names can be resolved with EF projections inside the data layer.
/// </summary>
public interface IProgramRepository : IGenericRepository<Program>
{
    Task<IReadOnlyList<ProgramDto>> ListWithDetailsAsync(CancellationToken cancellationToken = default);
}