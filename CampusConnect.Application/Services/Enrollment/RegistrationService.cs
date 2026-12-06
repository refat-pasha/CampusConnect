using CampusConnect.Application.DTOs.Enrollment;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Options;
using CampusConnect.Application.Rules;
using CampusConnect.Domain.Common;
using Microsoft.Extensions.Options;

namespace CampusConnect.Application.Services.Enrollment;

public interface IRegistrationService
{
    /// <summary>Everything the registration screen renders, in one round trip.</summary>
    Task<Result<RegistrationPageDto>> GetRegistrationPageAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    /// <summary>Runs the rule engine without changing anything, for a pre-flight check.</summary>
    Task<RegistrationCheckResultDto> CheckEligibilityAsync(
        Guid studentId,
        Guid offeringId,
        CancellationToken cancellationToken = default);

    /// <summary>Registers the student, re-evaluating every rule inside the operation.</summary>
    Task<Result<StudentRegistrationDto>> RegisterAsync(
        Guid studentId,
        Guid offeringId,
        CancellationToken cancellationToken = default);

    /// <summary>Drops a course. Permitted only inside the semester's drop window.</summary>
    Task<Result> DropAsync(
        Guid studentId,
        Guid registrationId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Orchestrates registration: gathers the data the rule engine needs, delegates every
/// decision to it, then persists the outcome. This service contains no rules of its own —
/// that separation is what makes the engine exhaustively testable in isolation.
/// </summary>
public sealed class RegistrationService(
    IRegistrationRepository repository,
    IAppDbContext db,
    IOptions<RegistrationPolicyOptions> policyOptions,
    IDateTimeProvider clock) : IRegistrationService
{
    private readonly RegistrationPolicyOptions _policy = policyOptions.Value;

    public async Task<Result<RegistrationPageDto>> GetRegistrationPageAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var student = await repository.GetStudentSnapshotAsync(studentId, cancellationToken);
        if (student is null)
        {
            return Result<RegistrationPageDto>.Fail(
                Error.NotFound("student_not_found", "Student record was not found."));
        }

        var semester = await repository.GetCurrentSemesterAsync(cancellationToken);
        if (semester is null)
        {
            return Result<RegistrationPageDto>.Fail(
                Error.Rule("no_active_semester", "There is no active semester to register for."));
        }

        var context = await BuildContextAsync(student, semester, cancellationToken);
        var registrations =
            await repository.GetStudentRegistrationsAsync(studentId, cancellationToken);

        // Courses the student already holds are hidden; the list below is what is still
        // available to add.
        var available = context.Offerings
            .Where(o => !context.RegisteredOfferingIds.Contains(o.Id))
            .Select(o => BuildOfferableCourse(o, context))
            .ToList();

        return Result<RegistrationPageDto>.Success(new RegistrationPageDto
        {
            StudentId = student.Id,
            StudentName = $"{student.FirstName} {student.LastName}",
            StudentNumber = student.StudentNumber,
            SemesterId = semester.Id,
            SemesterName = semester.Name,
            IsRegistrationOpen = semester.RegistrationOpenToday,
            IsDropWindowOpen = semester.DropWindowOpenToday,
            CurrentCredits = student.RegisteredCredits,
            MinimumCredits = _policy.MinCredits,
            MaximumCredits = _policy.MaxCredits,
            ProbationMaximumCredits = _policy.ProbationMaxCredits,
            StudentStatus = student.Status.ToString(),
            CurrentRegistrations =
            [
                .. registrations.Select(r => new StudentRegistrationDto
                {
                    RegistrationId = r.Id,
                    OfferingId = r.OfferingId,
                    CourseCode = r.CourseCode,
                    Title = r.Title,
                    CreditHours = r.CreditHours,
                    SectionCode = r.SectionCode,
                    TeacherName = r.TeacherName,
                    Status = r.Status,
                    RegisteredAt = r.RegisteredAt,
                    DroppedAt = r.DroppedAt
                })
            ],
            AvailableCourses = available
        });
    }

    public async Task<RegistrationCheckResultDto> CheckEligibilityAsync(
        Guid studentId,
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        var student = await repository.GetStudentSnapshotAsync(studentId, cancellationToken);
        var semester = await repository.GetCurrentSemesterAsync(cancellationToken);

        if (student is null || semester is null)
        {
            return new RegistrationCheckResultDto
            {
                CanRegister = false,
                Violations =
                [
                    new RuleMessageDto("context_unavailable", "Registration context is unavailable.")
                ]
            };
        }

        var context = await BuildContextAsync(student, semester, cancellationToken);
        var offering = context.Offerings.FirstOrDefault(o => o.Id == offeringId);

        return offering is null
            ? new RegistrationCheckResultDto
            {
                CanRegister = false,
                Violations =
                [
                    new RuleMessageDto(
                        "offering_not_found", "The selected course offering no longer exists.")
                ]
            }
            : ToDto(RunEngine(offering, context));
    }

    public async Task<Result<StudentRegistrationDto>> RegisterAsync(
        Guid studentId,
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        var student = await repository.GetStudentSnapshotAsync(studentId, cancellationToken);
        var semester = await repository.GetCurrentSemesterAsync(cancellationToken);

        if (student is null)
        {
            return Result<StudentRegistrationDto>.Fail(
                Error.NotFound("student_not_found", "Student record was not found."));
        }

        if (semester is null)
        {
            return Result<StudentRegistrationDto>.Fail(
                Error.Rule("no_active_semester", "There is no active semester to register for."));
        }

        var context = await BuildContextAsync(student, semester, cancellationToken);
        var offering = context.Offerings.FirstOrDefault(o => o.Id == offeringId);

        if (offering is null)
        {
            return Result<StudentRegistrationDto>.Fail(
                Error.NotFound("offering_not_found", "The selected course offering was not found."));
        }

        // Re-evaluate inside the operation. The UI's earlier check is only a hint: seats
        // and other students' registrations may have changed since the page loaded.
        var decision = RunEngine(offering, context);

        if (!decision.CanRegister)
        {
            return Result<StudentRegistrationDto>.Fail(decision.Violations.ToArray());
        }

        try
        {
            var registrationId = await db.AddRegistrationAsync(
                studentId, offeringId, offering.CreditHours, cancellationToken);

            return Result<StudentRegistrationDto>.Success(new StudentRegistrationDto
            {
                RegistrationId = registrationId,
                OfferingId = offering.Id,
                CourseCode = offering.CourseCode,
                Title = offering.Title,
                CreditHours = offering.CreditHours,
                SectionCode = offering.SectionCode,
                TeacherName = offering.TeacherName,
                Status = "Registered",
                RegisteredAt = clock.UtcNow
            });
        }
        catch (Exception ex) when (IsDuplicateKey(ex))
        {
            // The unique index on (OfferingId, StudentId) is the real guarantee. Losing
            // that race is an expected outcome, not a crash, so it is translated into a
            // friendly conflict instead of propagating a provider-specific exception.
            return Result<StudentRegistrationDto>.Fail(Error.Conflict(
                RegistrationRuleCodes.AlreadyRegistered,
                "You are already registered for this course."));
        }
    }

    /// <summary>
    /// Recognises a unique-constraint violation without naming EF Core or a specific
    /// provider, keeping this layer free of persistence-framework types.
    /// </summary>
    private static bool IsDuplicateKey(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            // SQL Server surfaces a unique-constraint break as error 2601 / 2627.
            if (current.GetType().Name == "SqlException" &&
                current.Message.Contains("UNIQUE", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            // EF wraps provider exceptions; a failed update also surfaces here.
            if (current.GetType().Name == "DbUpdateException")
            {
                return true;
            }
        }

        return false;
    }

    public async Task<Result> DropAsync(
        Guid studentId,
        Guid registrationId,
        CancellationToken cancellationToken = default)
    {
        var registration = await db.GetRegistrationAsync(registrationId, studentId, cancellationToken);

        if (registration is null)
        {
            return Result.Failure(Error.NotFound(
                "registration_not_found", "That registration was not found."));
        }

        // Dropping outside the window would let a student shed a failing grade before it
        // is recorded, so the window is enforced rather than advisory.
        var semester = await repository.GetCurrentSemesterAsync(cancellationToken);

        if (semester is null || !semester.DropWindowOpenToday)
        {
            return Result.Failure(Error.Rule(
                "drop_window_closed",
                "The add/drop window for this semester has closed."));
        }

        // This is where a minimum load actually bites: dropping is the only operation that
        // can take a student below it. It is deliberately not an add-path rule — see
        // RegistrationRuleEngine.EvaluateCredits, where enforcing it would deadlock the
        // student out of ever raising their load.
        var remaining = registration.CurrentRegisteredCredits - registration.CreditHours;

        if (remaining < _policy.MinCredits)
        {
            return Result.Failure(Error.Rule(
                RegistrationRuleCodes.BelowMinimumCredits,
                $"Dropping {registration.CourseCode} would leave you with " +
                $"{remaining:0.##} credits, below the {_policy.MinCredits:0.##} credit minimum. " +
                "Add another course first, or speak to the registrar."));
        }

        await db.DropRegistrationAsync(registrationId, cancellationToken);

        return Result.Success();
    }

    // ---- Engine plumbing ----------------------------------------------

    /// <summary>
    /// Loads everything the engine needs once, so evaluating forty course options costs a
    /// fixed handful of queries rather than a query per course.
    /// </summary>
    private async Task<EvaluationContext> BuildContextAsync(
        RegistrationStudentSnapshot student,
        RegistrationSemesterSnapshot semester,
        CancellationToken cancellationToken)
    {
        var offerings = await repository.GetOfferingSnapshotsAsync(semester.Id, cancellationToken);

        var registeredIds =
            (await repository.GetRegisteredOfferingIdsAsync(student.Id, cancellationToken)).ToHashSet();

        var courseIds = offerings.Select(o => o.CourseId).Distinct().ToArray();

        var prerequisites = await repository.GetPrerequisitesAsync(courseIds, cancellationToken);
        var attempts = await repository.GetCompletedAttemptsAsync(student.Id, cancellationToken);
        var curriculum =
            (await repository.GetCurriculumAsync(student.ProgramId, cancellationToken))
            .ToDictionary(c => c.CourseId, c => c.SemesterNumber);

        return new EvaluationContext(
            student, semester, offerings, registeredIds, prerequisites, attempts, curriculum);
    }

    /// <summary>
    /// Translates gathered context into the engine's plain request and evaluates it.
    /// All rule knowledge lives inside <see cref="RegistrationRuleEngine"/>.
    /// </summary>
    private RegistrationDecision RunEngine(OfferingSnapshot offering, EvaluationContext context)
    {
        var prerequisitesForCourse = context.Prerequisites
            .Where(p => p.CourseId == offering.CourseId)
            .Select(p => new PrerequisiteRequirement(
                p.PrerequisiteCourseId, p.PrerequisiteCode, p.PrerequisiteTitle, p.MinimumGradePoint))
            .ToList();

        var attemptsForStudent = context.Attempts
            .Select(a => new PrerequisiteAttempt(a.CourseId, a.GradePoint, a.Passed))
            .ToList();

        var inCurriculum = context.Curriculum.TryGetValue(offering.CourseId, out var semesterNumber);

        var request = new RegistrationRequest(
            offering.Id,
            offering.CourseCode,
            offering.Title,
            offering.CreditHours,
            offering.Level,
            offering.IsOpenForRegistration,
            offering.SeatsRemaining,
            context.Semester.RegistrationOpenToday,
            context.Semester.DropWindowOpenToday,
            context.Semester.IsCurrent,
            context.Student.Id,
            context.Student.Status,

            // Year of study is approximated from accumulated credits, which is enough for
            // the advisory curriculum warning.
            SemesterNumberFor(context.Student.RegisteredCredits),
            context.Student.RegisteredCredits,
            _policy.MinCredits,
            _policy.MaxCredits,
            _policy.ProbationMaxCredits,
            context.RegisteredOfferingIds.Contains(offering.Id),
            prerequisitesForCourse,
            attemptsForStudent,
            inCurriculum,
            inCurriculum ? semesterNumber : 0);

        return RegistrationRuleEngine.Evaluate(request);
    }

    /// <summary>Approximates the current year of study from earned credits (30 per year).</summary>
    private static int SemesterNumberFor(decimal earnedCredits)
        => Math.Clamp((int)(earnedCredits / 30m) + 1, 1, 8);

    private static RegistrationCheckResultDto ToDto(RegistrationDecision decision) => new()
    {
        CanRegister = decision.CanRegister,
        ProjectedCredits = decision.ProjectedCredits,
        Violations = [.. decision.Violations.Select(v => new RuleMessageDto(v.Code, v.Message))],
        Warnings = [.. decision.Warnings.Select(w => new RuleMessageDto(w.Code, w.Message))]
    };

    /// <summary>
    /// Builds one offerable course. Instance (not static) because it runs the engine, which
    /// reads the injected credit policy.
    /// </summary>
    private OfferableCourseDto BuildOfferableCourse(
        OfferingSnapshot offering,
        EvaluationContext context)
    {
        var decision = RunEngine(offering, context);

        // Prerequisites not yet passed, shown before the student even tries to register.
        var missing = context.Prerequisites
            .Where(p => p.CourseId == offering.CourseId)
            .Where(p => context.Attempts.All(a =>
                a.CourseId != p.PrerequisiteCourseId || !a.Passed))
            .Select(p => p.PrerequisiteCode)
            .ToList();

        var inCurriculum = context.Curriculum.TryGetValue(offering.CourseId, out var semesterNumber);

        return new OfferableCourseDto
        {
            OfferingId = offering.Id,
            CourseId = offering.CourseId,
            CourseCode = offering.CourseCode,
            Title = offering.Title,
            CreditHours = offering.CreditHours,
            Level = offering.Level,
            SectionCode = offering.SectionCode,
            TeacherName = offering.TeacherName,
            SeatsRemaining = offering.SeatsRemaining,
            DeliveryMode = offering.DeliveryMode,
            MissingPrerequisites = missing,
            InCurriculum = inCurriculum,
            CurriculumSemesterNumber = inCurriculum ? semesterNumber : 0,
            Eligibility = ToDto(decision)
        };
    }

    /// <summary>Data gathered once and reused for every offering evaluated.</summary>
    private sealed record EvaluationContext(
        RegistrationStudentSnapshot Student,
        RegistrationSemesterSnapshot Semester,
        IReadOnlyList<OfferingSnapshot> Offerings,
        HashSet<Guid> RegisteredOfferingIds,
        IReadOnlyList<PrerequisiteSnapshot> Prerequisites,
        IReadOnlyList<PrerequisiteAttemptSnapshot> Attempts,
        IReadOnlyDictionary<Guid, int> Curriculum);
}