namespace CampusConnect.Infrastructure.Repositories;

using CampusConnect.Application.DTOs.Analytics;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Enums;
using CampusConnect.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Dashboard aggregates resolved as SQL projections.
/// <para>
/// Two rules are load-bearing here. First, no ratio is computed in SQL: a division inside a
/// projection becomes integer or provider-specific arithmetic, so the caller receives raw counts
/// and does the maths itself. Second, the service awaits every query sequentially, because one
/// scoped <see cref="AppDbContext"/> cannot serve concurrent operations.
/// </para>
/// </summary>
public sealed class DashboardRepository(AppDbContext db) : IDashboardRepository
{
    public async Task<InstitutionTotals> GetInstitutionTotalsAsync(CancellationToken cancellationToken = default)
    {
        // Six independent counts. Deliberately not Task.WhenAll: a single DbContext per request
        // throws "A second operation was started on this context instance" under concurrency.
        var totalStudents = await db.Students.CountAsync(cancellationToken);
        var activeStudents = await db.Students.CountAsync(s => s.IsActive, cancellationToken);
        var totalTeachers = await db.Teachers.CountAsync(cancellationToken);
        var activeTeachers = await db.Teachers.CountAsync(t => t.IsActive, cancellationToken);
        var totalCourses = await db.Courses.CountAsync(cancellationToken);
        var activeOfferings = await db.CourseOfferings.CountAsync(o => o.IsActive, cancellationToken);

        var activeRegistrations = await db.CourseRegistrations.CountAsync(
            r => r.Status == RegistrationStatus.Registered, cancellationToken);

        return new InstitutionTotals(
            totalStudents, activeStudents, totalTeachers, activeTeachers,
            totalCourses, activeOfferings, activeRegistrations);
    }

    public async Task<IReadOnlyList<ChartPoint>> GetStudentsByDepartmentAsync(
        CancellationToken cancellationToken = default)
    {
        // Soft-deleted departments are already hidden by the global query filter, so a student
        // whose department was removed does not create a phantom "unknown" bucket here.
        return await db.Students
            .AsNoTracking()
            .GroupBy(s => new { s.DepartmentId, s.Department.Name })
            .Select(g => new ChartPoint { Label = g.Key.Name, Value = g.Count() })
            .OrderByDescending(p => p.Value)
            .ThenBy(p => p.Label)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ChartPoint>> GetStudentsByStatusAsync(
        CancellationToken cancellationToken = default)
    {
        return await db.Students
            .AsNoTracking()
            .GroupBy(s => s.Status)
            .Select(g => new ChartPoint { Label = g.Key.ToString(), Value = g.Count() })
            .OrderBy(p => p.Label)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ChartPoint>> GetStudentsByGenderAsync(
        CancellationToken cancellationToken = default)
    {
        return await db.Students
            .AsNoTracking()
            .GroupBy(s => s.Gender)
            .Select(g => new ChartPoint { Label = g.Key.ToString(), Value = g.Count() })
            .OrderBy(p => p.Label)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ChartPoint>> GetRegistrationTrendAsync(
        int take,
        CancellationToken cancellationToken = default)
    {
        // Grouped by semester rather than by calendar month: the registrar thinks in terms.
        return await db.CourseRegistrations
            .AsNoTracking()
            .GroupBy(r => new { r.Offering.SemesterId, r.Offering.Semester.Name })
            .Select(g => new ChartPoint { Label = g.Key.Name, Value = g.Count() })
            .OrderBy(p => p.Label)
            .Take(take)
            .ToListAsync(cancellationToken);
    }
    public async Task<IReadOnlyList<ChartPoint>> GetGradeDistributionAsync(
        CancellationToken cancellationToken = default)
    {
        // Only published results. An unpublished grade is still being negotiated by the
        // teacher and the registrar, and must not appear in an institutional statistic.
        return await db.CourseResults
            .AsNoTracking()
            .Where(r => r.IsPublished && r.LetterGrade != null)
            .GroupBy(r => r.LetterGrade)
            .Select(g => new ChartPoint { Label = g.Key!, Value = g.Count() })
            .OrderBy(p => p.Label)
            .ToListAsync(cancellationToken);
    }

    public async Task<ResultPublicationCounts> GetResultPublicationCountsAsync(
        CancellationToken cancellationToken = default)
    {
        var total = await db.CourseResults.CountAsync(cancellationToken);
        var published = await db.CourseResults.CountAsync(r => r.IsPublished, cancellationToken);

        return new ResultPublicationCounts(total, published, total - published);
    }

    public async Task<DepartmentTotals> GetDepartmentTotalsAsync(
        Guid departmentId,
        CancellationToken cancellationToken = default)
    {
        var students = await db.Students.CountAsync(s => s.DepartmentId == departmentId, cancellationToken);
        var teachers = await db.Teachers.CountAsync(t => t.DepartmentId == departmentId, cancellationToken);
        var courses = await db.Courses.CountAsync(c => c.DepartmentId == departmentId, cancellationToken);

        // Offerings and registrations join through the course, because an offering belongs to a
        // course which belongs to a department. Scoping on the offering's own columns would miss
        // the department entirely: CourseOffering has no DepartmentId of its own.
        var offerings = await db.CourseOfferings.CountAsync(
            o => o.Course.DepartmentId == departmentId, cancellationToken);

        var registrations = await db.CourseRegistrations.CountAsync(
            r => r.Offering.Course.DepartmentId == departmentId &&
                 r.Status == RegistrationStatus.Registered,
            cancellationToken);

        return new DepartmentTotals(students, teachers, courses, offerings, registrations);
    }

    public async Task<IReadOnlyList<ChartPoint>> GetDepartmentStudentsByProgramAsync(
        Guid departmentId,
        CancellationToken cancellationToken = default)
    {
        return await db.Students
            .AsNoTracking()
            .Where(s => s.DepartmentId == departmentId)
            .GroupBy(s => new { s.ProgramId, s.Program.Name })
            .Select(g => new ChartPoint { Label = g.Key.Name, Value = g.Count() })
            .OrderByDescending(p => p.Value)
            .ThenBy(p => p.Label)
            .ToListAsync(cancellationToken);
    }

    public async Task<TeacherTotals> GetTeacherTotalsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default)
    {
        // Reused as a subquery rather than joined, so each Count stays a single round trip.
        var offeringIds = db.CourseOfferings
            .Where(o => o.TeacherId == teacherId)
            .Select(o => o.Id);

        var sectionCount = await db.CourseOfferings.CountAsync(
            o => o.TeacherId == teacherId && o.IsActive, cancellationToken);

        // EnrolledCount is the cached figure maintained by the registration service, so summing
        // it avoids counting registration rows for every offering.
        var studentCount = await db.CourseOfferings
            .Where(o => o.TeacherId == teacherId && o.IsActive)
            .SumAsync(o => (int?)o.EnrolledCount, cancellationToken) ?? 0;

        // "Awaiting grading" means a submission that exists but carries no marks yet.
        var awaitingGrading = await db.AssignmentSubmissions.CountAsync(
            s => offeringIds.Contains(s.Assignment.OfferingId) && s.MarksAwarded == null,
            cancellationToken);

        var sessionsHeld = await db.AttendanceSessions.CountAsync(
            s => offeringIds.Contains(s.OfferingId), cancellationToken);

        // "Expected" is one session per active weekly meeting slot. Only a count for the
        // completion ratio; the caller computes the percentage.
        var sessionsExpected = await db.ClassSchedules.CountAsync(
            s => offeringIds.Contains(s.OfferingId) && s.IsActive, cancellationToken);

        return new TeacherTotals(
            sectionCount, studentCount, awaitingGrading, sessionsHeld, sessionsExpected);
    }

    public async Task<IReadOnlyList<ChartPoint>> GetTeacherWorkloadAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default)
    {
        return await db.CourseOfferings
            .AsNoTracking()
            .Where(o => o.TeacherId == teacherId && o.IsActive)
            .Select(o => new ChartPoint
            {
                Label = o.Course.Code + " · " + o.SectionCode,
                Value = o.EnrolledCount
            })
            .OrderByDescending(p => p.Value)
            .ThenBy(p => p.Label)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UpcomingItemDto>> GetTeacherUpcomingAsync(
        Guid teacherId,
        int take,
        CancellationToken cancellationToken = default)
    {
        return await db.Exams
            .AsNoTracking()
            .Where(e => e.Offering.TeacherId == teacherId && e.StartsAt >= DateTime.UtcNow)
            .OrderBy(e => e.StartsAt)
            .Take(take)
            .Select(e => new UpcomingItemDto
            {
                Title = e.Title,
                Subtitle = e.Offering.Course.Code + " · " + e.Offering.SectionCode,
                DueAt = e.StartsAt,
                Kind = "Exam"
            })
            .ToListAsync(cancellationToken);
    }
    public async Task<StudentTotals?> GetStudentTotalsAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        // Null rather than a zeroed record when the student does not exist, so the service can
        // report a genuine access problem instead of rendering an empty but authoritative-looking
        // dashboard.
        var cgpa = await db.Students
            .AsNoTracking()
            .Where(s => s.Id == studentId)
            .Select(s => new { s.CurrentCgpa })
            .FirstOrDefaultAsync(cancellationToken);

        if (cgpa is null)
        {
            return null;
        }

        // Shared filter: only courses the student is actively enrolled in. Dropped and
        // waitlisted rows must not contribute to any figure below.
        var registered = db.CourseRegistrations
            .Where(r => r.StudentId == studentId && r.Status == RegistrationStatus.Registered);

        var credits = await registered.SumAsync(r => (decimal?)r.CreditHours, cancellationToken) ?? 0m;
        var courses = await registered.CountAsync(cancellationToken);

        // Attendance is joined through the session's offering so only the courses this student
        // is actually enrolled in contribute. Summing raw status counts across every session in
        // the institution would produce a meaningless number.
        var attendance = await db.StudentAttendances
            .AsNoTracking()
            .Where(a => a.StudentId == studentId &&
                        registered.Any(r => r.OfferingId == a.Session.OfferingId))
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var held = attendance.Sum(a => a.Count);
        var present = attendance.FirstOrDefault(a => a.Status == AttendanceStatus.Present)?.Count ?? 0;
        var late = attendance.FirstOrDefault(a => a.Status == AttendanceStatus.Late)?.Count ?? 0;

        var pendingAssignments = await db.AssignmentSubmissions.CountAsync(
            s => s.StudentId == studentId && s.MarksAwarded == null &&
                  registered.Any(r => r.OfferingId == s.Assignment.OfferingId),
            cancellationToken);

        // Discounts are folded in so a scholarship reduces what the tile claims is owed.
        //
        // Loaded as rows and summed here rather than aggregated in SQL. The previous version
        // grouped by the sheet's own Id — which makes every group exactly one sheet — and then
        // took FirstOrDefaultAsync, so the tile reported the balance of one arbitrary sheet
        // instead of the student's total. A student with a settled first-year sheet and current
        // arrears saw "0.00" and believed they owed nothing.
        //
        // The row count is bounded by how many fee sheets one student has, so materialising
        // them costs nothing and keeps the per-sheet zero floor identical to
        // FeeBalanceCalculator and the fee page.
        var feeSheets = await db.StudentFees
            .AsNoTracking()
            .Where(f => f.StudentId == studentId && f.Status != FeeStatus.Cancelled)
            .Select(f => new { f.TotalAmount, f.DiscountAmount, f.PaidAmount })
            .ToListAsync(cancellationToken);

        var balance = feeSheets.Sum(f =>
            Math.Max(0m, f.TotalAmount - f.DiscountAmount - f.PaidAmount));

        var feePaid = feeSheets.Sum(f => f.PaidAmount);

        return new StudentTotals(
            credits, cgpa.CurrentCgpa, courses, held, present, late,
            pendingAssignments, balance, feePaid);
    }
    public async Task<IReadOnlyList<ChartPoint>> GetStudentAttendanceByCourseAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        // Grouped per offering so the student sees a bar per course, not one institution-wide
        // number. Primary value is sessions held, secondary is sessions actually attended, so
        // the script can draw attendance against the total.
        var rows = await db.StudentAttendances
            .AsNoTracking()
            .Where(a => a.StudentId == studentId)
            .GroupBy(a => new { a.Session.Offering.Course.Code, a.Session.Offering.SectionCode })
            .Select(g => new
            {
                Code = g.Key.Code,
                Label = g.Key.Code + " · " + g.Key.SectionCode,
                // An excused absence is approved leave, so it leaves the denominator.
                Held = g.Count(x => x.Status != AttendanceStatus.Excused),
                Attended = g.Count(x => x.Status == AttendanceStatus.Present ||
                                        x.Status == AttendanceStatus.Late)
            })
            .OrderBy(x => x.Code)
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new ChartPoint
            {
                Label = r.Label,
                Value = r.Held,
                SecondaryValue = r.Attended
            })
            .ToList();
    }

    public async Task<IReadOnlyList<ChartPoint>> GetStudentGradeDistributionAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        return await db.CourseResults
            .AsNoTracking()
            .Where(r => r.StudentId == studentId && r.IsPublished && r.LetterGrade != null)
            .GroupBy(r => r.LetterGrade)
            .Select(g => new ChartPoint { Label = g.Key!, Value = g.Count() })
            .OrderBy(p => p.Label)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<UpcomingItemDto>> GetStudentUpcomingAsync(
        Guid studentId,
        int take,
        CancellationToken cancellationToken = default)
    {
        var registered = db.CourseRegistrations
            .Where(r => r.StudentId == studentId && r.Status == RegistrationStatus.Registered)
            .Select(r => r.OfferingId);

        // Assignment deadlines for the student's registered courses.
        var deadlines = await db.Assignments
            .AsNoTracking()
            .Where(a => registered.Contains(a.OfferingId) && a.IsPublished && a.DueAt >= DateTime.UtcNow)
            .OrderBy(a => a.DueAt)
            .Take(take)
            .Select(a => new UpcomingItemDto
            {
                Title = a.Title,
                Subtitle = a.Offering.Course.Code,
                DueAt = a.DueAt,
                Kind = "Assignment"
            })
            .ToListAsync(cancellationToken);

        if (deadlines.Count >= take)
        {
            return deadlines;
        }

        // Exams fill the remaining slots. Both halves are merged and re-sorted by the caller, so
        // the earliest deadline wins regardless of which query happened to run first.
        var exams = await db.Exams
            .AsNoTracking()
            .Where(e => registered.Contains(e.OfferingId) && e.StartsAt >= DateTime.UtcNow)
            .OrderBy(e => e.StartsAt)
            .Take(take - deadlines.Count)
            .Select(e => new UpcomingItemDto
            {
                Title = e.Title,
                Subtitle = e.Offering.Course.Code,
                DueAt = e.StartsAt,
                Kind = "Exam"
            })
            .ToListAsync(cancellationToken);

        return deadlines.Concat(exams).ToList();
    }
    public async Task<FinanceTotals> GetFinanceTotalsAsync(CancellationToken cancellationToken = default)
    {
        // Cancelled sheets are excluded from every money figure: finance voids them, so counting
        // them would overstate what the institution is owed.
        var sheets = await db.StudentFees
            .AsNoTracking()
            .Where(f => f.Status != FeeStatus.Cancelled)
            .GroupBy(f => f.Id)
            .Select(g => new
            {
                Total = g.Sum(f => f.TotalAmount),
                Discount = g.Sum(f => f.DiscountAmount),
                Paid = g.Sum(f => f.PaidAmount)
            })
            .ToListAsync(cancellationToken);

        var billed = sheets.Sum(s => s.Total);
        var discounted = sheets.Sum(s => s.Discount);
        var collected = sheets.Sum(s => s.Paid);
        var outstanding = Math.Max(0m, billed - discounted - collected);
        var sheetsOutstanding = sheets.Count(s => s.Total - s.Discount - s.Paid > 0m);

        return new FinanceTotals(billed, discounted, collected, outstanding, sheetsOutstanding);
    }

    public async Task<IReadOnlyList<ChartPoint>> GetPaymentsByMethodAsync(
        CancellationToken cancellationToken = default)
    {
        // Reversed payments are kept for audit but must never inflate a collection figure.
        return await db.Payments
            .AsNoTracking()
            .Where(p => p.Status == PaymentStatus.Recorded)
            .GroupBy(p => p.Method)
            .Select(g => new ChartPoint { Label = g.Key.ToString(), Value = g.Sum(p => p.Amount) })
            .OrderByDescending(p => p.Value)
            .ThenBy(p => p.Label)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ChartPoint>> GetOutstandingByCategoryAsync(
        CancellationToken cancellationToken = default)
    {
        // Outstanding money grouped by the academic year of the structure it was billed under,
        // which is how the finance office chases arrears.
        return await db.StudentFees
            .AsNoTracking()
            .Where(f => f.Status != FeeStatus.Cancelled &&
                        f.TotalAmount - f.DiscountAmount - f.PaidAmount > 0m)
            .GroupBy(f => f.FeeStructure.AcademicYear)
            .Select(g => new ChartPoint
            {
                Label = g.Key,
                Value = g.Sum(f => f.TotalAmount - f.DiscountAmount - f.PaidAmount)
            })
            .OrderBy(p => p.Label)
            .ToListAsync(cancellationToken);
    }
}