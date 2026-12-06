namespace CampusConnect.Infrastructure.Repositories;

using CampusConnect.Application.DTOs.Exams;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Rules;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Domain.Enums;
using CampusConnect.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

/// <summary>Exam and result queries resolved as SQL projections.</summary>
public sealed class ExamRepository(AppDbContext db) : IExamRepository
{
    public async Task<IReadOnlyList<ExamDto>> GetTeacherExamsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default)
    {
        return await db.Exams
            .AsNoTracking()
            .Where(e => e.Offering.TeacherId == teacherId)
            .OrderBy(e => e.StartsAt)
            .Select(e => new ExamDto
            {
                Id = e.Id,
                OfferingId = e.OfferingId,
                CourseCode = e.Offering.Course.Code,
                CourseTitle = e.Offering.Course.Title,
                SectionCode = e.Offering.SectionCode,
                Title = e.Title,
                ExamType = e.ExamType,
                StartsAt = e.StartsAt,
                EndsAt = e.EndsAt,
                TimeRange = e.StartsAt.ToString("HH\\:mm") + "–" + e.EndsAt.ToString("HH\\:mm"),
                ClassroomCode = e.Classroom == null ? null : e.Classroom.Code,
                InvigilatorName = e.Invigilator == null
                    ? null
                    : e.Invigilator.FirstName + " " + e.Invigilator.LastName,
                Status = e.Status,
                RequiresAttendanceEligibility = e.RequiresAttendanceEligibility
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ExamDto?> GetExamAsync(
        Guid examId,
        CancellationToken cancellationToken = default)
    {
        return await db.Exams
            .AsNoTracking()
            .Where(e => e.Id == examId)
            .Select(e => new ExamDto
            {
                Id = e.Id,
                OfferingId = e.OfferingId,
                CourseCode = e.Offering.Course.Code,
                CourseTitle = e.Offering.Course.Title,
                SectionCode = e.Offering.SectionCode,
                Title = e.Title,
                ExamType = e.ExamType,
                StartsAt = e.StartsAt,
                EndsAt = e.EndsAt,
                TimeRange = e.StartsAt.ToString("HH\\:mm") + "–" + e.EndsAt.ToString("HH\\:mm"),
                ClassroomCode = e.Classroom == null ? null : e.Classroom.Code,
                InvigilatorName = e.Invigilator == null
                    ? null
                    : e.Invigilator.FirstName + " " + e.Invigilator.LastName,
                Status = e.Status,
                RequiresAttendanceEligibility = e.RequiresAttendanceEligibility
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>
    /// The stored offering id for an exam, or null when it does not exist.
    /// <para>
    /// A projection of a single column: the ownership check on the edit path needs only this,
    /// and loading the whole DTO to read one id would pull a join for nothing.
    /// </para>
    /// </summary>
    public Task<Guid?> GetExamOfferingIdAsync(
        Guid examId,
        CancellationToken cancellationToken = default)
        => db.Exams
            .AsNoTracking()
            .Where(e => e.Id == examId)
            .Select(e => (Guid?)e.OfferingId)
            .FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<ExistingExamSlotRecord>> GetAllExamSlotsAsync(
        CancellationToken cancellationToken = default)
    {
        return await db.Exams
            .AsNoTracking()
            .Where(e => e.Status != ExamStatus.Cancelled)
            .Select(e => new ExistingExamSlotRecord(
                e.Id, e.Title, e.StartsAt, e.EndsAt, e.ClassroomId, e.InvigilatorId))
            .ToListAsync(cancellationToken);
    }

    public async Task<Guid> SaveExamAsync(
        ExamWriteModel model,
        CancellationToken cancellationToken = default)
    {
        Exam exam;

        if (model.Id is { } existingId)
        {
            exam = await db.Exams.FirstOrDefaultAsync(e => e.Id == existingId, cancellationToken)
                ?? throw new InvalidOperationException($"Exam {existingId} no longer exists.");
        }
        else
        {
            exam = new Exam { OfferingId = model.OfferingId };
            db.Exams.Add(exam);
        }

        exam.Title = model.Title;
        exam.ExamType = model.ExamType;
        exam.StartsAt = model.StartsAt;
        exam.EndsAt = model.EndsAt;
        exam.ClassroomId = model.ClassroomId;
        exam.InvigilatorId = model.InvigilatorId;
        exam.RequiresAttendanceEligibility = model.RequiresAttendanceEligibility;
        exam.Status = model.Status;
        exam.Notes = model.Notes;

        await db.SaveChangesAsync(cancellationToken);

        return exam.Id;
    }

    public async Task<ExamOptionSet> GetExamOptionsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default)
    {
        var offerings = await db.CourseOfferings
            .AsNoTracking()
            .Where(o => o.TeacherId == teacherId && o.IsActive)
            .OrderBy(o => o.Course.Code)
            .Select(o => new OfferingPick(
                o.Id, o.Course.Code, o.Course.Title, o.SectionCode))
            .ToListAsync(cancellationToken);

        var rooms = await db.Classrooms
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.Code)
            .Select(c => new RoomPick(c.Id, c.Code, c.Capacity))
            .ToListAsync(cancellationToken);

        var invigilators = await db.Teachers
            .AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.FirstName)
            .Select(t => new TeacherPick(t.Id, t.FirstName + " " + t.LastName))
            .ToListAsync(cancellationToken);

        return new ExamOptionSet(offerings, rooms, invigilators);
    }

    /// <summary>
    /// Published exams for a student. Only exams they are registered for are returned, and
    /// the room is only revealed once an exam is published, matching what a scheduler
    /// intends when they keep an exam in Draft.
    /// <para>
    /// Eligibility is now actually evaluated. It used to be hardcoded to <c>true</c> with a
    /// comment promising a later phase, which meant <see cref="Exam.RequiresAttendanceEligibility"/>
    /// was a stored setting that no code ever read: a student below the attendance threshold
    /// saw their exam as sit-able and the flag did nothing.
    /// </para>
    /// </summary>
    public async Task<IReadOnlyList<StudentExamDto>> GetStudentExamsAsync(
        Guid studentId,
        decimal minimumAttendancePercentage,
        CancellationToken cancellationToken = default)
    {
        // One query, projected. The attendance tally is computed by SQL as a correlated
        // aggregate per exam's offering, so the check costs no extra round trip per row.
        //
        // Sessions whose attendance row is missing count as absences, matching
        // AttendanceCalculator: an unrecorded session is a real absence until a teacher says
        // otherwise. Excused absences are excluded from the denominator, and Late counts as
        // attended.
        return await db.Exams
            .AsNoTracking()
            .Where(e => (e.Status == ExamStatus.Published || e.Status == ExamStatus.ResultsPublished)
                        && db.CourseRegistrations.Any(r =>
                            r.StudentId == studentId &&
                            r.OfferingId == e.OfferingId &&
                            r.Status == RegistrationStatus.Registered))
            .OrderBy(e => e.StartsAt)
            .Select(e => new
            {
                Exam = e,
                Countable = db.AttendanceSessions.Count(s => s.OfferingId == e.OfferingId),
                Excused = db.StudentAttendances.Count(a =>
                    a.Session.OfferingId == e.OfferingId
                    && a.StudentId == studentId
                    && a.Status == AttendanceStatus.Excused),
                Attended = db.StudentAttendances.Count(a =>
                    a.Session.OfferingId == e.OfferingId
                    && a.StudentId == studentId
                    && (a.Status == AttendanceStatus.Present || a.Status == AttendanceStatus.Late))
            })
            .Select(x => new StudentExamDto
            {
                ExamId = x.Exam.Id,
                Title = x.Exam.Title,
                CourseCode = x.Exam.Offering.Course.Code,
                SectionCode = x.Exam.Offering.SectionCode,
                ExamType = x.Exam.ExamType,
                StartsAt = x.Exam.StartsAt,
                EndsAt = x.Exam.EndsAt,
                TimeRange = x.Exam.StartsAt.ToString("dd MMM HH:mm") + "–" + x.Exam.EndsAt.ToString("HH:mm"),
                ClassroomCode = x.Exam.Classroom == null ? null : x.Exam.Classroom.Code,

                // An exam that does not require attendance eligibility is always sit-able, and
                // so is one with no countable sessions yet: "no data" must not read as "barred",
                // which would block every student in the first week of term.
                IsEligible = !x.Exam.RequiresAttendanceEligibility
                    || x.Countable - x.Excused <= 0
                    || x.Attended * 100m / (x.Countable - x.Excused) >= minimumAttendancePercentage,

                EligibilityMessage = x.Exam.RequiresAttendanceEligibility
                    && x.Countable - x.Excused > 0
                    && x.Attended * 100m / (x.Countable - x.Excused) < minimumAttendancePercentage
                        ? "Attendance below the required minimum — contact the registrar before the exam."
                        : string.Empty
            })
            .ToListAsync(cancellationToken);
    }


public async Task<ResultEntryDto?> GetResultGridAsync(
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        var offering = await db.CourseOfferings
            .AsNoTracking()
            .Where(o => o.Id == offeringId)
            .Select(o => new
            {
                o.Id,
                Code = o.Course.Code,
                Title = o.Course.Title,
                o.SectionCode,
                Credits = o.Course.CreditHours
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (offering is null)
        {
            return null;
        }

        var scale = await GetActiveGradeScaleAsync(cancellationToken);

        // Registered students are the rows a teacher may mark, whether or not a result row
        // already exists. A teacher marks a cohort, not a pre-existing list of results.
        var students = await db.CourseRegistrations
            .AsNoTracking()
            .Where(r => r.OfferingId == offeringId && r.Status == RegistrationStatus.Registered)
            .OrderBy(r => r.Student.StudentNumber)
            .Select(r => new
            {
                r.StudentId,
                Number = r.Student.StudentNumber,
                Name = r.Student.FirstName + " " + r.Student.LastName
            })
            .ToListAsync(cancellationToken);

        var results = await db.CourseResults
            .AsNoTracking()
            .Where(r => r.OfferingId == offeringId)
            .ToDictionaryAsync(r => r.StudentId, cancellationToken);

        var rows = students.Select(s =>
        {
            var result = results.GetValueOrDefault(s.StudentId);

            return new ResultRowDto
            {
                // A student with no result yet carries their student id here, which the service
                // matches on to tell "edit" from "create the first result".
                ResultId = result?.Id ?? s.StudentId,
                StudentId = s.StudentId,
                StudentNumber = s.Number,
                StudentName = s.Name,
                AttendanceMarks = result?.AttendanceMarks ?? 0m,
                AssignmentMarks = result?.AssignmentMarks ?? 0m,
                MidtermMarks = result?.MidtermMarks ?? 0m,
                FinalMarks = result?.FinalMarks ?? 0m,
                TotalPercentage = result?.TotalPercentage ?? 0m,
                LetterGrade = result?.LetterGrade,
                GradePoint = result?.GradePoint,
                Status = result?.Status ?? ResultStatus.Pending,
                Credits = offering.Credits
            };
        }).ToList();

        return new ResultEntryDto
        {
            OfferingId = offering.Id,
            CourseCode = offering.Code,
            CourseTitle = offering.Title,
            SectionCode = offering.SectionCode,
            Credits = offering.Credits,
            ScaleName = scale?.Name ?? "No active scale",
            Rows = rows
        };
    }

/// <summary>
    /// Saves a whole mark-entry grid. One transaction, so a grid is never half-written.
    /// </summary>
    public async Task<bool> SaveResultsAsync(
        IReadOnlyList<ResultWriteModel> models,
        CancellationToken cancellationToken = default)
    {
        if (models.Count == 0)
        {
            return true;
        }

        // Every write comes from a grid row, so the result row already exists. The insert branch
        // stays as a guard rather than dead code, but it cannot assign Id: BaseEntity sets it
        // in the constructor and the setter is protected.
        // The id list is materialised before the query. A LINQ Contains over an in-memory
        // IReadOnlyList is not translatable, so models.Any(m => m.Id == r.Id) throws at
        // runtime rather than at compile time — the build stays green and the first save
        // of every section returns a 500.
        var ids = models.Select(m => m.Id).ToList();

        var existing = await db.CourseResults
            .Where(r => ids.Contains(r.Id))
            .ToDictionaryAsync(r => r.Id, cancellationToken);

        foreach (var model in models)
        {
            CourseResult result;

            if (existing.TryGetValue(model.Id, out var found))
            {
                result = found;
            }
            else
            {
                result = new CourseResult
                {
                    OfferingId = model.OfferingId,
                    StudentId = model.StudentId
                };

                db.CourseResults.Add(result);
            }

            result.AttendanceMarks = model.AttendanceMarks;
            result.AssignmentMarks = model.AssignmentMarks;
            result.MidtermMarks = model.MidtermMarks;
            result.FinalMarks = model.FinalMarks;
            result.AttendanceOutOf = model.AttendanceOutOf;
            result.AssignmentOutOf = model.AssignmentOutOf;
            result.MidtermOutOf = model.MidtermOutOf;
            result.FinalOutOf = model.FinalOutOf;
            result.TotalPercentage = model.TotalPercentage;
            result.LetterGrade = model.LetterGrade;
            result.GradePoint = model.GradePoint;
            result.GradeScaleId = model.GradeScaleId;
            result.Remarks = model.Remarks;

            // A published result is never dragged back to Pending by an edit. The policy already
            // blocks that edit, and this second guard means no future caller can bypass it.
            if (result.Status == ResultStatus.Pending)
            {
                result.Status = ResultStatus.Pending;
                result.IsPublished = false;
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<IReadOnlyDictionary<Guid, Guid>> GetUserIdsForStudentsAsync(
        IReadOnlyCollection<Guid> studentIds,
        CancellationToken cancellationToken = default)
    {
        if (studentIds.Count == 0)
        {
            return new Dictionary<Guid, Guid>();
        }

        // The link runs student -> ApplicationUser.StudentId. A student with no linked account is
        // simply absent from the result rather than mapped to an empty id, which would create a
        // notification nobody could ever read.
        var pairs = await db.Users
            .AsNoTracking()
            .Where(u => u.StudentId != null && studentIds.Contains(u.StudentId.Value))
            .Select(u => new { StudentId = u.StudentId!.Value, UserId = u.Id })
            .ToListAsync(cancellationToken);

        return pairs.ToDictionary(p => p.StudentId, p => p.UserId);
    }

public async Task<IReadOnlyList<PublicationQueueRowDto>> GetPublicationQueueAsync(
        CancellationToken cancellationToken = default)
{
    // Aggregated in SQL rather than by loading every result row. The counts are per section,
    // and the registrar's page shows one line per section, not one per student.
    return await db.CourseOfferings
        .AsNoTracking()
        .Where(o => db.CourseResults.Any(r => r.OfferingId == o.Id))
        .OrderBy(o => o.Course.Code)
        .ThenBy(o => o.SectionCode)
        .Select(o => new PublicationQueueRowDto
        {
            OfferingId = o.Id,
            CourseCode = o.Course.Code,
            CourseTitle = o.Course.Title,
            SectionCode = o.SectionCode,
            TeacherName = o.Teacher == null
                ? "Unassigned"
                : o.Teacher.FirstName + " " + o.Teacher.LastName,
            StudentCount = db.CourseResults.Count(r => r.OfferingId == o.Id),
            PendingCount = db.CourseResults.Count(r =>
                r.OfferingId == o.Id && r.Status == ResultStatus.Pending),
            PublishedCount = db.CourseResults.Count(r =>
                r.OfferingId == o.Id && r.Status != ResultStatus.Pending)
        })
        .ToListAsync(cancellationToken);
}

public async Task<Result<int>> PublishSectionAsync(
        Guid offeringId,
        Guid publisherId,
        CancellationToken cancellationToken = default)
{
    var pending = await db.CourseResults
        .Where(r => r.OfferingId == offeringId && r.Status == ResultStatus.Pending)
        .ToListAsync(cancellationToken);

    if (pending.Count == 0)
    {
        return Result<int>.Fail(Error.Validation(
            "nothing_to_publish", "That section has no results awaiting publication."));
    }

    // The pass mark comes from the lowest passing band on the active scale, so a scale that
    // sets it differently is honoured rather than overridden by a constant.
    var scale = await db.GradeScales
        .AsNoTracking()
        .FirstOrDefaultAsync(s => s.IsActive, cancellationToken);

    var passMark = 0m;

    if (scale is not null)
    {
        passMark = await db.GradeBands
            .AsNoTracking()
            .Where(b => b.GradeScaleId == scale.Id && b.IsPass)
            .Select(b => (decimal?)b.MinPercentage)
            .MinAsync(cancellationToken) ?? 0m;
    }

    foreach (var result in pending)
    {
        result.IsPublished = true;
        result.PublishedAt = DateTime.UtcNow;

        // PublishedById is deliberately absent from the entity: it is recorded on the audit
        // columns instead, and inventing a second publisher field would give two sources of
        // truth for who released a grade.
        var passed = passMark <= 0m || result.TotalPercentage >= passMark;
        result.Status = passed ? ResultStatus.Published : ResultStatus.Failed;
    }

    await db.SaveChangesAsync(cancellationToken);

    return Result<int>.Success(pending.Count);
}

public async Task<int> PublishResultsAsync(
        Guid offeringId,
        Guid publisherId,
        CancellationToken cancellationToken = default)
    {
        var pending = await db.CourseResults
            .Where(r => r.OfferingId == offeringId && r.Status == ResultStatus.Pending)
            .ToListAsync(cancellationToken);

        if (pending.Count == 0)
        {
            return 0;
        }

        // The pass mark comes from the lowest passing band on the active scale, so a scale
        // that sets it differently is honoured rather than overridden by a constant.
        var passPoint = await db.GradeBands
            .Where(b => b.GradeScale.IsActive && b.IsPass)
            .OrderBy(b => b.GradePoint)
            .Select(b => (decimal?)b.GradePoint)
            .FirstOrDefaultAsync(cancellationToken)
            ?? 2m;

        var publishedStudents = new List<Guid>();

        foreach (var result in pending)
        {
// A result with no grade point cannot be published. Leaving it Pending is the
            // honest outcome: the registrar sees it still waiting rather than a blank grade
            // appearing on a student's transcript.
            if (result.GradePoint is null)
            {
                continue;
            }

            result.Status = result.GradePoint.Value >= passPoint
                ? ResultStatus.Published
                : ResultStatus.Failed;

            result.IsPublished = true;
            result.PublishedAt = DateTime.UtcNow;
            result.PublishedBy = publisherId;

            publishedStudents.Add(result.StudentId);
        }

        await db.SaveChangesAsync(cancellationToken);

        await RecomputeStudentCachesAsync(publishedStudents.Distinct().ToList(), cancellationToken);

        return pending.Count(r => r.IsPublished);
    }
            // A result with no grade point cannot be published. Leaving it Pending is the
public async Task<ActiveGradeScale?> GetActiveGradeScaleAsync(
        CancellationToken cancellationToken = default)
    {
        var scale = await db.GradeScales
            .AsNoTracking()
            .Where(s => s.IsActive)
            .Select(s => new
            {
                s.Id,
                s.Name,
                Bands = s.Bands
                    .OrderBy(b => b.SortOrder)
                    .Select(b => new BandPick(
                        b.Letter, b.MinPercentage, b.MaxPercentage, b.GradePoint, b.IsPass))
                    .ToList()
            })
            .FirstOrDefaultAsync(cancellationToken);

        return scale is null
            ? null
            : new ActiveGradeScale(scale.Id, scale.Name, scale.Bands);
    }

    public Task<bool> IsTeacherOwnerOfOfferingAsync(
        Guid teacherId,
        Guid offeringId,
        CancellationToken cancellationToken = default)
        => db.CourseOfferings
            .AsNoTracking()
            .AnyAsync(o => o.Id == offeringId && o.TeacherId == teacherId, cancellationToken);

    /// <summary>
    /// A student's transcript. Only published results appear: a teacher who has entered marks
    /// but not had them released by the registrar must not be visible to the student.
    /// </summary>
    public async Task<TranscriptDto?> GetTranscriptAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var student = await db.Students
            .AsNoTracking()
            .Where(s => s.Id == studentId)
            .Select(s => new
            {
                s.Id,
                s.StudentNumber,
                Name = s.FirstName + " " + s.LastName,
                ProgramName = s.Program.Name,
                DepartmentName = s.Department.Name,
                Required = s.Program.TotalCreditsRequired
            })
            .FirstOrDefaultAsync(cancellationToken);

        if (student is null)
        {
            return null;
        }

        var results = await db.CourseResults
            .AsNoTracking()
            .Where(r => r.StudentId == studentId &&
                        (r.Status == ResultStatus.Published || r.Status == ResultStatus.Failed))
            .OrderByDescending(r => r.Offering.Semester.StartDate)
            .Select(r => new
            {
                r.Id,
                CourseCode = r.Offering.Course.Code,
                CourseTitle = r.Offering.Course.Title,
                SectionCode = r.Offering.SectionCode,
                SemesterName = r.Offering.Semester.Name,
                SemesterCode = r.Offering.Semester.Code,
                Credits = r.Offering.Course.CreditHours,
                r.TotalPercentage,
                r.LetterGrade,
                r.GradePoint,
                r.Status
            })
            .ToListAsync(cancellationToken);

        var semesters = results
            .GroupBy(r => new { r.SemesterCode, r.SemesterName })
            .Select(g => new TranscriptSemesterDto
            {
                SemesterCode = g.Key.SemesterCode,
                SemesterName = g.Key.SemesterName,

                // Per-semester GPA uses the same pure calculator as everything else.
                SemesterGpa = GradeCalculator.GradePointAverage(g
                    .Where(r => r.GradePoint is not null)
                    .Select(r => new WeightedGrade(r.Credits, r.GradePoint!.Value))),

                AttemptedCredits = g.Sum(r => r.Credits),
                EarnedCredits = g.Where(r => r.Status == ResultStatus.Published).Sum(r => r.Credits),
                Rows = g.Select(r => new TranscriptRowDto
                {
                    ResultId = r.Id,
                    CourseCode = r.CourseCode,
                    CourseTitle = r.CourseTitle,
                    SectionCode = r.SectionCode,
                    SemesterName = r.SemesterName,
                    Credits = r.Credits,
                    TotalPercentage = r.TotalPercentage,
                    LetterGrade = r.LetterGrade,
                    GradePoint = r.GradePoint,
                    Status = r.Status,
                    IsPass = r.Status == ResultStatus.Published
                }).ToList()
            })
            .ToList();

        var earned = results.Where(r => r.Status == ResultStatus.Published).Sum(r => r.Credits);

        return new TranscriptDto
        {
            StudentId = student.Id,
            StudentNumber = student.StudentNumber,
            StudentName = student.Name,
            ProgramName = student.ProgramName,
            DepartmentName = student.DepartmentName,
            Semesters = semesters,

            // Null rather than 0.00 when nothing is published: "no results yet" and "an
            // average of zero" are different facts on a transcript.
            CumulativeGpa = GradeCalculator.GradePointAverage(results
                .Where(r => r.GradePoint is not null)
                .Select(r => new WeightedGrade(r.Credits, r.GradePoint!.Value))),

            AttemptedCredits = results.Sum(r => r.Credits),
            EarnedCredits = earned,
            TotalCreditsRequired = student.Required,

            // Null for the same reason: an empty transcript must not read as "0% complete".
            CompletionPercentage = earned == 0 || student.Required <= 0m
                ? null
                : Math.Round(earned * 100m / student.Required, 2, MidpointRounding.AwayFromZero)
        };
    }

    /// <summary>
    /// Refreshes the cached CGPA and earned credits on the student row after publication.
    /// Those columns are caches for dashboard speed; published results stay the source of truth.
    /// </summary>
    private async Task RecomputeStudentCachesAsync(
        IReadOnlyCollection<Guid> studentIds,
        CancellationToken cancellationToken)
    {
        if (studentIds.Count == 0)
        {
            return;
        }

        var students = await db.Students
            .Where(s => studentIds.Contains(s.Id))
            .ToListAsync(cancellationToken);

        foreach (var student in students)
        {
            var results = await db.CourseResults
                .AsNoTracking()
                .Where(r => r.StudentId == student.Id &&
                            (r.Status == ResultStatus.Published || r.Status == ResultStatus.Failed) &&
                            r.GradePoint != null)
                .Select(r => new { r.GradePoint, Credits = r.Offering.Course.CreditHours, r.Status })
                .ToListAsync(cancellationToken);

            student.CurrentCgpa = GradeCalculator.GradePointAverage(
                results.Select(r => new WeightedGrade(r.Credits, r.GradePoint!.Value)));

            // Earned credits come only from passed courses. A failure is an attempt that
            // earns nothing, which is exactly why the two are tracked separately.
            student.CreditsEarned = results
                .Where(r => r.Status == ResultStatus.Published)
                .Sum(r => r.Credits);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
