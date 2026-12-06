using CampusConnect.Application.Common;
using CampusConnect.Application.DTOs.Academics;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Services.Common;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.Academics;

namespace CampusConnect.Application.Services.Academics;

public interface ISemesterService : ICrudService<SemesterDto, SemesterFormDto>
{
    Task<IReadOnlyList<SemesterDto>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>The semester flagged current, or the newest active one as a fallback.</summary>
    Task<SemesterDto?> GetCurrentAsync(CancellationToken cancellationToken = default);

    /// <summary>Marks one semester current, clearing the flag on every other.</summary>
    Task<Result> SetCurrentAsync(Guid id, CancellationToken cancellationToken = default);
}

public sealed class SemesterService : CrudServiceBase<Semester, SemesterDto, SemesterFormDto>, ISemesterService
{
    private readonly IGenericRepository<Semester> _semesters;
    private readonly IDateTimeProvider _clock;

    public SemesterService(IGenericRepository<Semester> repository, IUnitOfWork unitOfWork)
        : base(repository, unitOfWork)
    {
        _semesters = repository;
        _clock = SystemClock.Instance;
    }

    protected override string EntityName => "Semester";

    protected override SemesterDto MapToDto(Semester entity) => new()
    {
        Id = entity.Id,
        Name = entity.Name,
        Code = entity.Code,
        AcademicYear = entity.AcademicYear,
        Term = entity.Term.ToString(),
        StartDate = entity.StartDate,
        EndDate = entity.EndDate,
        RegistrationStart = entity.RegistrationStart,
        RegistrationEnd = entity.RegistrationEnd,
        DropStart = entity.DropStart,
        DropEnd = entity.DropEnd,
        ExamStart = entity.ExamStart,
        ExamEnd = entity.ExamEnd,
        IsRegistrationOpen = entity.IsRegistrationOpen,
        IsCurrent = entity.IsCurrent,
        IsActive = entity.IsActive,
        RegistrationOpenNow = entity.IsRegistrationOpenOn(_clock.Today)
    };

    /// <summary>
    /// Projects in SQL. The DTO carries <c>OfferingCount</c>, which is a child count, and the
    /// registration-window flag is computed from the caller's clock.
    /// </summary>
    protected override IQueryable<SemesterDto> ProjectToDto(IQueryable<Semester> query)
        => query.Select(s => new SemesterDto
        {
            Id = s.Id,
            Name = s.Name,
            Code = s.Code,
            AcademicYear = s.AcademicYear,
            Term = s.Term.ToString(),
            StartDate = s.StartDate,
            EndDate = s.EndDate,
            RegistrationStart = s.RegistrationStart,
            RegistrationEnd = s.RegistrationEnd,
            DropStart = s.DropStart,
            DropEnd = s.DropEnd,
            ExamStart = s.ExamStart,
            ExamEnd = s.ExamEnd,
            IsRegistrationOpen = s.IsRegistrationOpen,
            IsCurrent = s.IsCurrent,
            IsActive = s.IsActive,
            OfferingCount = s.Offerings.Count
        });

    protected override void MapToEntity(SemesterFormDto form, Semester entity)
        => MapToEntity(form, entity, isNew: true);

    protected override void MapToEntity(SemesterFormDto form, Semester entity, bool isNew)
    {
        entity.Name = form.Name.Trim();
        entity.Code = form.Code.Trim().ToUpperInvariant();
        entity.AcademicYear = form.AcademicYear;
        entity.Term = form.Term;
        entity.StartDate = form.StartDate;
        entity.EndDate = form.EndDate;
        entity.RegistrationStart = form.RegistrationStart;
        entity.RegistrationEnd = form.RegistrationEnd;
        entity.DropStart = form.DropStart;
        entity.DropEnd = form.DropEnd;
        entity.ExamStart = form.ExamStart;
        entity.ExamEnd = form.ExamEnd;
        entity.IsRegistrationOpen = form.IsRegistrationOpen;
        entity.IsActive = form.IsActive;
    }
/// <summary>
    /// Checks the unique code and, importantly, that the calendar dates are in a coherent
    /// order. A semester whose exams precede registration is unusable by the rule engine.
    /// </summary>
    protected override async Task<IReadOnlyList<Error>> ValidateAsync(
        SemesterFormDto form,
        Semester? existing,
        CancellationToken cancellationToken)
    {
        var errors = new List<Error>();
        var code = form.Code.Trim().ToUpperInvariant();

        if (await _semesters.AnyAsync(x => x.Code == code && (existing == null || x.Id != existing.Id), cancellationToken))
        {
            errors.Add(Error.Conflict("duplicate_code", $"A semester with code '{code}' already exists."));
        }

        if (form.EndDate < form.StartDate)
        {
            errors.Add(Error.Validation("date_order", "The end date must be on or after the start date."));
        }

        if (form.RegistrationEnd < form.RegistrationStart)
        {
            errors.Add(Error.Validation("registration_order", "Registration must close on or after it opens."));
        }

        if (form.DropEnd < form.DropStart)
        {
            errors.Add(Error.Validation("drop_order", "The drop window must close on or after it opens."));
        }

        if (form.ExamEnd < form.ExamStart)
        {
            errors.Add(Error.Validation("exam_order", "Exams must end on or after they start."));
        }

        if (form.RegistrationStart < form.StartDate)
        {
            errors.Add(Error.Validation("registration_before_term", "Registration cannot open before the semester starts."));
        }

        if (form.ExamEnd > form.EndDate)
        {
            errors.Add(Error.Validation("exam_after_term", "Exams cannot finish after the semester ends."));
        }

        return errors;
    }

    protected override IQueryable<Semester> ApplyFilters(IQueryable<Semester> query, ListQuery filter)
    {
        if (filter.ActiveOnly)
        {
            query = query.Where(x => x.IsActive);
        }

        if (!string.IsNullOrWhiteSpace(filter.Search))
        {
            var term = filter.Search.Trim();
            query = query.Where(x => x.Name.Contains(term) || x.Code.Contains(term));
        }

        return query;
    }

    protected override IQueryable<Semester> ApplyOrdering(IQueryable<Semester> query, ListQuery filter)
        => filter.SortDirection == SortDirection.Ascending
            ? query.OrderBy(x => x.StartDate).ThenBy(x => x.Id)
            : query.OrderByDescending(x => x.StartDate).ThenBy(x => x.Id);

    public async Task<IReadOnlyList<SemesterDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var entities = await _semesters.ListAsync(
            _semesters.ListQueryable().OrderByDescending(x => x.StartDate),
            cancellationToken);

        return entities.Select(MapToDto).ToList();
    }

    public async Task<SemesterDto?> GetCurrentAsync(CancellationToken cancellationToken = default)
    {
        var entities = await _semesters.ListAsync(
            _semesters.ListQueryable()
                .Where(x => x.IsActive)
                .OrderByDescending(x => x.IsCurrent)
                .ThenByDescending(x => x.StartDate),
            cancellationToken);

        return entities.Select(MapToDto).FirstOrDefault();
    }

    /// <summary>
    /// Enforces the "at most one current semester" rule. A filtered unique index also
    /// guards this at the database level; clearing first prevents an index violation.
    /// </summary>
    public async Task<Result> SetCurrentAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var target = await GetEntityOrThrowAsync(id, cancellationToken);

        var others = await _semesters.ListAsync(
            _semesters.ListQueryable().Where(x => x.IsCurrent && x.Id != id),
            cancellationToken);

        foreach (var semester in others)
        {
            semester.IsCurrent = false;
            _semesters.Update(semester);
        }

        target.IsCurrent = true;
        _semesters.Update(target);

        await UnitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}