using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CampusConnect.Infrastructure.Repositories;

/// <summary>
/// Program-specific queries. Related names (department, student counts) are resolved with
/// projections inside the data layer, because the Application layer must not reference
/// EF Core and untracked navigation properties are not populated.
/// </summary>
public sealed class ProgramRepository(AppDbContext context)
    : EfRepository<Program>(context), IProgramRepository
{
    public async Task<IReadOnlyList<ProgramDto>> ListWithDetailsAsync(
        CancellationToken cancellationToken = default)
    {
        return await DbSet
            .AsNoTracking()
            .Select(p => new ProgramDto
            {
                Id = p.Id,
                Code = p.Code,
                Name = p.Name,
                Description = p.Description,
                Level = p.Level.ToString(),
                DurationInSemesters = p.DurationInSemesters,
                TotalCreditsRequired = p.TotalCreditsRequired,
                DepartmentId = p.DepartmentId,
                DepartmentName = p.Department.Name,
                IsActive = p.IsActive,
                StudentCount = p.Students.Count,
                CourseCount = p.Curriculum.Count
            })
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);
    }
}