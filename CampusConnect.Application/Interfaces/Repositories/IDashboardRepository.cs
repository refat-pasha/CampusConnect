namespace CampusConnect.Application.Interfaces.Repositories;

using CampusConnect.Application.DTOs.Analytics;

/// <summary>
/// Aggregate queries behind the dashboards. Every method returns raw counts or a flat
/// projection; the Application layer turns them into percentages and ratios so the arithmetic
/// stays unit-testable and identical for every dashboard.
/// </summary>
public interface IDashboardRepository
{
    // ---- Institution-wide (admin / registrar) ----

    Task<InstitutionTotals> GetInstitutionTotalsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChartPoint>> GetStudentsByDepartmentAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChartPoint>> GetStudentsByStatusAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChartPoint>> GetStudentsByGenderAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChartPoint>> GetRegistrationTrendAsync(
        int take,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChartPoint>> GetGradeDistributionAsync(CancellationToken cancellationToken = default);

    Task<ResultPublicationCounts> GetResultPublicationCountsAsync(
        CancellationToken cancellationToken = default);

    // ---- Department scoped ----

    Task<DepartmentTotals> GetDepartmentTotalsAsync(
        Guid departmentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChartPoint>> GetDepartmentStudentsByProgramAsync(
        Guid departmentId,
        CancellationToken cancellationToken = default);

    // ---- Teacher scoped ----

    Task<TeacherTotals> GetTeacherTotalsAsync(Guid teacherId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChartPoint>> GetTeacherWorkloadAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UpcomingItemDto>> GetTeacherUpcomingAsync(
        Guid teacherId,
        int take,
        CancellationToken cancellationToken = default);

    // ---- Student scoped ----

    Task<StudentTotals?> GetStudentTotalsAsync(Guid studentId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChartPoint>> GetStudentAttendanceByCourseAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChartPoint>> GetStudentGradeDistributionAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<UpcomingItemDto>> GetStudentUpcomingAsync(
        Guid studentId,
        int take,
        CancellationToken cancellationToken = default);

    // ---- Finance ----

    Task<FinanceTotals> GetFinanceTotalsAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChartPoint>> GetPaymentsByMethodAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChartPoint>> GetOutstandingByCategoryAsync(CancellationToken cancellationToken = default);
}

/// <summary>Headline counts across the whole institution.</summary>
public sealed record InstitutionTotals(
    int TotalStudents,
    int ActiveStudents,
    int TotalTeachers,
    int ActiveTeachers,
    int TotalCourses,
    int ActiveOfferings,
    int ActiveRegistrations);

/// <summary>Counts for one department, used by the DepartmentAdmin dashboard.</summary>
public sealed record DepartmentTotals(
    int Students,
    int Teachers,
    int Courses,
    int Offerings,
    int Registrations);

/// <summary>Counts for one teacher's own sections.</summary>
public sealed record TeacherTotals(
    int SectionCount,
    int StudentCount,
    int AssignmentsAwaitingGrading,
    int AttendanceSessionsHeld,
    int AttendanceSessionsExpected);

/// <summary>Counts for one student's own record.</summary>
public sealed record StudentTotals(
    decimal RegisteredCredits,
    decimal? Cgpa,
    int CoursesInProgress,
    int AttendanceHeld,
    int AttendancePresent,
    int AttendanceLate,
    int AssignmentsPending,
    decimal FeeBalance,
    decimal FeePaid);

/// <summary>How much has been graded versus how much the registrar has released.</summary>
public sealed record ResultPublicationCounts(int Total, int Published, int Pending);

/// <summary>Money totals. <c>Collectible</c> is billed less discounts, before payments.</summary>
public sealed record FinanceTotals(
    decimal Billed,
    decimal Discounted,
    decimal Collected,
    decimal Outstanding,
    int SheetsOutstanding);