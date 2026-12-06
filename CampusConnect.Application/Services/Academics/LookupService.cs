using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Entities.Academics;

namespace CampusConnect.Application.Services.Academics;

/// <summary>A department/program/batch option, with the parent link the client filters on.</summary>
public sealed record LookupOption(Guid Value, string Text, Guid? ParentId = null);

/// <summary>Everything the academic forms need to render their dropdowns in one round trip.</summary>
public sealed class FormLookups
{
    public IReadOnlyList<LookupOption> Departments { get; init; } = [];

    public IReadOnlyList<LookupOption> Programs { get; init; } = [];

    public IReadOnlyList<LookupOption> Batches { get; init; } = [];
}

/// <summary>
/// Reads the small, heavily-reused reference lists that populate form dropdowns.
/// <para>
/// Batches had no reader at all before this: the student form requires a batch, and the only
/// way to enumerate them was an EF query, which the Web layer must not contain. This keeps
/// that query behind the same repository abstraction as everything else.
/// </para>
/// </summary>
public interface ILookupService
{
    Task<FormLookups> GetAcademicLookupsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LookupOption>> GetDepartmentsAsync(CancellationToken cancellationToken = default);
}

public sealed class LookupService(
    IGenericRepository<Department> departments,
    IGenericRepository<Program> programs,
    IGenericRepository<Batch> batches) : ILookupService
{
    public async Task<FormLookups> GetAcademicLookupsAsync(CancellationToken cancellationToken = default)
    {
        // Sequential, never Task.WhenAll: every repository call in a request shares one scoped
        // DbContext, and EF throws "A second operation was started on this context instance"
        // when two queries overlap.
        var departmentOptions = await GetDepartmentsAsync(cancellationToken);

        var programOptions = await programs.ToListAsync(
            programs.ListQueryable()
                .Where(p => p.IsActive)
                .OrderBy(p => p.Name)
                .Select(p => new LookupOption(
                    p.Id,
                    p.Code + " — " + p.Name,
                    p.DepartmentId)),
            cancellationToken);

        var batchOptions = await batches.ToListAsync(
            batches.ListQueryable()
                .Where(b => b.IsActive)
                .OrderByDescending(b => b.AdmissionDate)
                .Select(b => new LookupOption(
                    b.Id,
                    b.Code + " — " + b.Name,
                    b.ProgramId)),
            cancellationToken);

        return new FormLookups
        {
            Departments = departmentOptions,
            Programs = programOptions,
            Batches = batchOptions
        };
    }

    public Task<IReadOnlyList<LookupOption>> GetDepartmentsAsync(
        CancellationToken cancellationToken = default)
        => departments.ToListAsync(
            departments.ListQueryable()
                .Where(d => d.IsActive)
                .OrderBy(d => d.Name)
                .Select(d => new LookupOption(d.Id, d.Code + " — " + d.Name, null)),
            cancellationToken);
}
