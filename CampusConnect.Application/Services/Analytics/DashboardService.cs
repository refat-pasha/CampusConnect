namespace CampusConnect.Application.Services.Analytics;

using CampusConnect.Application.Common;
using CampusConnect.Application.DTOs.Analytics;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;

/// <summary>Which dashboard a signed-in user is entitled to see.</summary>
public enum DashboardKind
{
    Institution = 1,
    Department = 2,
    Teacher = 3,
    Student = 4,
    Finance = 5,
    Registrar = 6,
    None = 7
}

/// <summary>One assembled dashboard: a tile row, some charts and an optional deadline list.</summary>
public sealed class DashboardDto
{
    public DashboardKind Kind { get; init; } = DashboardKind.None;

    public string Title { get; init; } = "Dashboard";

    /// <summary>One line explaining the scope, e.g. "Scoped to Computer Science".</summary>
    public string? ScopeNote { get; init; }

    public IReadOnlyList<KpiTile> Tiles { get; init; } = Array.Empty<KpiTile>();

    public IReadOnlyList<ChartModel> Charts { get; init; } = Array.Empty<ChartModel>();

    public IReadOnlyList<UpcomingItemDto> Upcoming { get; init; } = Array.Empty<UpcomingItemDto>();

    /// <summary>
    /// True when the user is entitled to a dashboard but the database holds nothing to show.
    /// The view renders an empty state instead of a row of zeroes.
    /// </summary>
    public bool IsEmpty => Tiles.Count == 0 && Charts.All(c => c.IsEmpty);
}

public interface IDashboardService
{
    /// <summary>Institution-wide dashboard for administrators.</summary>
    Task<DashboardDto> BuildInstitutionAsync(CancellationToken cancellationToken = default);

    /// <summary>Academic analytics for the registrar, including result publication.</summary>
    Task<DashboardDto> BuildRegistrarAsync(CancellationToken cancellationToken = default);

    /// <summary>Scoped to the acting user's own department.</summary>
    Task<DashboardDto> BuildDepartmentAsync(CancellationToken cancellationToken = default);

    /// <summary>Scoped to the acting teacher's own sections.</summary>
    Task<DashboardDto> BuildTeacherAsync(CancellationToken cancellationToken = default);

    /// <summary>Scoped to the acting student's own record.</summary>
    Task<DashboardDto> BuildStudentAsync(CancellationToken cancellationToken = default);

    /// <summary>Money dashboards for the finance officer.</summary>
    Task<DashboardDto> BuildFinanceAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Builds role-scoped dashboards.
/// <para>
/// Two invariants are deliberate. Scope is derived from <see cref="ICurrentUser"/> — the claims
/// the request was authenticated with — never from a parameter, so a user cannot widen their own
/// dashboard by editing a URL. And every percentage is computed here rather than in SQL, where
/// integer division or provider-specific arithmetic would quietly produce a wrong figure.
/// </para>
/// <para>
/// This service exposes one method per role rather than switching on the role itself. Role names
/// live in Infrastructure (<c>AppRoles</c>), which this layer must not reference, so choosing a
/// dashboard from a role string here would mean either duplicating the constants or inlining
/// literals. The switch therefore belongs to the controller, which already depends on
/// <c>AppRoles</c> and expresses the choice through the named policies.
/// </para>
/// </summary>
public sealed class DashboardService(
    IDashboardRepository repository,
    ICurrentUser currentUser) : IDashboardService
{
    /// <summary>How many upcoming rows to show. Small enough to fit above the fold.</summary>
    private const int UpcomingLimit = 6;

    /// <summary>Semesters shown on the registration trend.</summary>
    private const int TrendLimit = 8;

    public async Task<DashboardDto> BuildInstitutionAsync(CancellationToken cancellationToken = default)
    {
        // Sequential awaits on purpose. One scoped DbContext per request cannot be used
        // concurrently, so Task.WhenAll here would throw at runtime, not at compile time.
        var totals = await repository.GetInstitutionTotalsAsync(cancellationToken);
        var byDepartment = await repository.GetStudentsByDepartmentAsync(cancellationToken);
        var byStatus = await repository.GetStudentsByStatusAsync(cancellationToken);
        var byGender = await repository.GetStudentsByGenderAsync(cancellationToken);
        var trend = await repository.GetRegistrationTrendAsync(TrendLimit, cancellationToken);

        var tiles = new List<KpiTile>
        {
            new()
            {
                Label = "Students",
                Value = totals.TotalStudents.ToString("N0"),
                Detail = $"{totals.ActiveStudents:N0} active",
                Tone = "info",
                Icon = "▣"
            },
            new()
            {
                Label = "Teachers",
                Value = totals.ActiveTeachers.ToString("N0"),
                Detail = totals.TotalTeachers == totals.ActiveTeachers
                    ? "all active"
                    : $"{totals.TotalTeachers - totals.ActiveTeachers:N0} inactive",
                Tone = "info",
                Icon = "▤"
            },
            new()
            {
                Label = "Courses",
                Value = totals.TotalCourses.ToString("N0"),
                Detail = "in the catalogue",
                Tone = "neutral",
                Icon = "▥"
            },
            new()
            {
                Label = "Active sections",
                Value = totals.ActiveOfferings.ToString("N0"),
                Detail = "open this term",
                Tone = "neutral",
                Icon = "◫"
            },
            new()
            {
                Label = "Enrollments",
                Value = totals.ActiveRegistrations.ToString("N0"),
                Detail = "actively registered",
                Tone = "success",
                Icon = "✓"
            }
        };

        var charts = new List<ChartModel>
        {
            new()
            {
                Id = "students-by-department",
                Title = "Students by department",
                Kind = ChartKind.Bar,
                Points = byDepartment,
                EmptyMessage = "No students have been admitted yet."
            },
            new()
            {
                Id = "students-by-status",
                Title = "Academic standing",
                Kind = ChartKind.Doughnut,
                Points = byStatus,
                EmptyMessage = "No students to categorise yet."
            },
            new()
            {
                Id = "students-by-gender",
                Title = "Gender distribution",
                Kind = ChartKind.Doughnut,
                Points = byGender,
                EmptyMessage = "No gender data recorded yet."
            },
            new()
            {
                Id = "registration-trend",
                Title = "Registrations per semester",
                Kind = ChartKind.Line,
                Points = trend,
                EmptyMessage = "No registrations recorded yet."
            }
        };

        return new DashboardDto
        {
            Kind = DashboardKind.Institution,
            Title = "Institution overview",
            ScopeNote = "All departments. Academic data only — money is on the finance dashboard.",
            Tiles = tiles,
            Charts = charts
        };
    }

    public async Task<DashboardDto> BuildRegistrarAsync(CancellationToken cancellationToken = default)
    {
        var totals = await repository.GetInstitutionTotalsAsync(cancellationToken);
        var publication = await repository.GetResultPublicationCountsAsync(cancellationToken);
        var grades = await repository.GetGradeDistributionAsync(cancellationToken);
        var trend = await repository.GetRegistrationTrendAsync(TrendLimit, cancellationToken);
        var byDepartment = await repository.GetStudentsByDepartmentAsync(cancellationToken);

        // Share of results already released. This is the registrar's own workload measure, so
        // the tone turns warning only once a real backlog exists.
        var publishedShare = Percentage(publication.Published, publication.Total);

        var tiles = new List<KpiTile>
        {
            new()
            {
                Label = "Students",
                Value = totals.TotalStudents.ToString("N0"),
                Detail = $"{totals.ActiveStudents:N0} active",
                Tone = "info",
                Icon = "▣"
            },
            new()
            {
                Label = "Results published",
                Value = $"{publishedShare:0.#}%",
                Detail = $"{publication.Published:N0} of {publication.Total:N0}",
                Tone = publication.Pending > 0 ? "warning" : "success",
                Icon = "◈"
            },
            new()
            {
                Label = "Awaiting publication",
                Value = publication.Pending.ToString("N0"),
                Detail = publication.Pending == 0
                    ? "nothing outstanding"
                    : "grades entered but not released",
                Tone = publication.Pending > 0 ? "warning" : "success",
                Icon = "◷"
            },
            new()
            {
                Label = "Active sections",
                Value = totals.ActiveOfferings.ToString("N0"),
                Detail = "this term",
                Tone = "neutral",
                Icon = "◫"
            }
        };

        var charts = new List<ChartModel>
        {
            new()
            {
                Id = "grade-distribution",
                Title = "Published grade distribution",
                Kind = ChartKind.Bar,
                Points = grades,
                EmptyMessage = "No results have been published yet."
            },
            new()
            {
                Id = "registrar-registration-trend",
                Title = "Registrations per semester",
                Kind = ChartKind.Line,
                Points = trend,
                EmptyMessage = "No registrations recorded yet."
            },
            new()
            {
                Id = "registrar-students-by-department",
                Title = "Students by department",
                Kind = ChartKind.Bar,
                Points = byDepartment,
                EmptyMessage = "No students have been admitted yet."
            }
        };

        return new DashboardDto
        {
            Kind = DashboardKind.Registrar,
            Title = "Registrar overview",
            ScopeNote = "Academic records across all departments.",
            Tiles = tiles,
            Charts = charts
        };
    }
    public async Task<DashboardDto> BuildDepartmentAsync(CancellationToken cancellationToken = default)
    {
        // The department comes from the signed-in user's claims, never from the request. An
        // unlinked account cannot silently widen its scope by editing a query string.
        if (currentUser.DepartmentId is not { } departmentId)
        {
            return UnlinkedAccount("department");
        }

        var totals = await repository.GetDepartmentTotalsAsync(departmentId, cancellationToken);
        var byProgram = await repository.GetDepartmentStudentsByProgramAsync(departmentId, cancellationToken);

        var tiles = new List<KpiTile>
        {
            new()
            {
                Label = "Students",
                Value = totals.Students.ToString("N0"),
                Detail = "in this department",
                Tone = "info",
                Icon = "▣"
            },
            new()
            {
                Label = "Teachers",
                Value = totals.Teachers.ToString("N0"),
                Detail = "teaching staff",
                Tone = "info",
                Icon = "▤"
            },
            new()
            {
                Label = "Courses",
                Value = totals.Courses.ToString("N0"),
                Detail = "owned by this department",
                Tone = "neutral",
                Icon = "▥"
            },
            new()
            {
                Label = "Sections",
                Value = totals.Offerings.ToString("N0"),
                Detail = "across all semesters",
                Tone = "neutral",
                Icon = "◫"
            },
            new()
            {
                Label = "Enrollments",
                Value = totals.Registrations.ToString("N0"),
                Detail = "actively registered",
                Tone = "success",
                Icon = "✓"
            }
        };

        var charts = new List<ChartModel>
        {
            new()
            {
                Id = "department-students-by-program",
                Title = "Students by program",
                Kind = ChartKind.Bar,
                Points = byProgram,
                EmptyMessage = "No students are enrolled in this department yet."
            }
        };

        return new DashboardDto
        {
            Kind = DashboardKind.Department,
            Title = "Department overview",
            ScopeNote = "Scoped to your own department.",
            Tiles = tiles,
            Charts = charts
        };
    }

    public async Task<DashboardDto> BuildTeacherAsync(CancellationToken cancellationToken = default)
    {
        if (currentUser.TeacherId is not { } teacherId)
        {
            return UnlinkedAccount("teacher");
        }

        var totals = await repository.GetTeacherTotalsAsync(teacherId, cancellationToken);
        var workload = await repository.GetTeacherWorkloadAsync(teacherId, cancellationToken);
        var upcoming = await repository.GetTeacherUpcomingAsync(teacherId, UpcomingLimit, cancellationToken);

        // Attendance-marking completeness. Expected is one record per active weekly slot, so a
        // figure far below 100% means classes are running unrecorded rather than that the
        // teacher is behind.
        var attendanceComplete = Percentage(totals.AttendanceSessionsHeld, totals.AttendanceSessionsExpected);

        var tiles = new List<KpiTile>
        {
            new()
            {
                Label = "My sections",
                Value = totals.SectionCount.ToString("N0"),
                Detail = "currently active",
                Tone = "info",
                Icon = "◫"
            },
            new()
            {
                Label = "My students",
                Value = totals.StudentCount.ToString("N0"),
                Detail = "enrolled across sections",
                Tone = "info",
                Icon = "▣"
            },
            new()
            {
                Label = "Awaiting grading",
                Value = totals.AssignmentsAwaitingGrading.ToString("N0"),
                Detail = totals.AssignmentsAwaitingGrading == 0
                    ? "nothing pending"
                    : "submissions without marks",
                Tone = totals.AssignmentsAwaitingGrading > 0 ? "warning" : "success",
                Icon = "✎"
            },
            new()
            {
                Label = "Attendance recorded",
                Value = $"{attendanceComplete:0.#}%",
                Detail = $"{totals.AttendanceSessionsHeld:N0} of " +
                         $"{totals.AttendanceSessionsExpected:N0} expected sessions",
                Tone = "neutral",
                Icon = "✓"
            }
        };

        var charts = new List<ChartModel>
        {
            new()
            {
                Id = "teacher-workload",
                Title = "Students per section",
                Kind = ChartKind.Bar,
                Points = workload,
                EmptyMessage = "You have no active sections this term."
            }
        };

        return new DashboardDto
        {
            Kind = DashboardKind.Teacher,
            Title = "My teaching dashboard",
            ScopeNote = "Scoped to your own sections.",
            Tiles = tiles,
            Charts = charts,
            Upcoming = OrderUpcoming(upcoming)
        };
    }
    public async Task<DashboardDto> BuildStudentAsync(CancellationToken cancellationToken = default)
    {
        if (currentUser.StudentId is not { } studentId)
        {
            return UnlinkedAccount("student");
        }

        var totals = await repository.GetStudentTotalsAsync(studentId, cancellationToken);

        // Null means no Student row backs this login. Showing zeroes would look like a real
        // record with no results, so this is reported as an account problem instead.
        if (totals is null)
        {
            return UnlinkedAccount("student");
        }

        var attendance = await repository.GetStudentAttendanceByCourseAsync(studentId, cancellationToken);
        var grades = await repository.GetStudentGradeDistributionAsync(studentId, cancellationToken);
        var upcoming = await repository.GetStudentUpcomingAsync(studentId, UpcomingLimit, cancellationToken);

        // Late counts as attended: the student was in the room, which is what attendance measures.
        var attended = totals.AttendancePresent + totals.AttendanceLate;
        var attendanceRate = Percentage(attended, totals.AttendanceHeld);

        // Tone reflects the 75% eligibility threshold the attendance policy already applies.
        var attendanceTone = totals.AttendanceHeld == 0
            ? "neutral"
            : attendanceRate >= 75m ? "success" : "danger";

        var tiles = new List<KpiTile>
        {
            new()
            {
                Label = "Registered credits",
                Value = totals.RegisteredCredits.ToString("0.##"),
                Detail = $"across {totals.CoursesInProgress:N0} courses",
                Tone = "info",
                Icon = "▥"
            },
            new()
            {
                Label = "CGPA",
                // Null until the first publication. Shown as a dash rather than 0.00, because a
                // student with no results does not have a failing average.
                Value = totals.Cgpa?.ToString("0.00") ?? "—",
                Detail = totals.Cgpa is null ? "no published results yet" : "cumulative",
                Tone = "neutral",
                Icon = "◈"
            },
            new()
            {
                Label = "Attendance",
                Value = totals.AttendanceHeld == 0 ? "—" : $"{attendanceRate:0.#}%",
                Detail = totals.AttendanceHeld == 0
                    ? "no sessions recorded"
                    : $"{attended:N0} of {totals.AttendanceHeld:N0} sessions",
                Tone = attendanceTone,
                Icon = "✓"
            },
            new()
            {
                Label = "Pending assignments",
                Value = totals.AssignmentsPending.ToString("N0"),
                Detail = totals.AssignmentsPending == 0 ? "all graded" : "submitted, not graded",
                Tone = totals.AssignmentsPending > 0 ? "warning" : "success",
                Icon = "✎"
            },
            new()
            {
                Label = "Fee balance",
                Value = MoneyFormat.Display(totals.FeeBalance),
                Detail = totals.FeeBalance <= 0m ? "nothing outstanding" : "due to the finance office",
                Tone = totals.FeeBalance <= 0m ? "success" : "danger",
                Icon = "¤"
            }
        };

        var charts = new List<ChartModel>
        {
            new()
            {
                Id = "student-attendance",
                Title = "Attendance per course",
                Kind = ChartKind.Bar,
                Points = attendance,
                EmptyMessage = "No attendance has been recorded for your courses yet."
            },
            new()
            {
                Id = "student-grades",
                Title = "Your published grades",
                Kind = ChartKind.Doughnut,
                Points = grades,
                EmptyMessage = "No results have been published to you yet."
            }
        };

        return new DashboardDto
        {
            Kind = DashboardKind.Student,
            Title = "My dashboard",
            ScopeNote = "Your own record only.",
            Tiles = tiles,
            Charts = charts,
            Upcoming = OrderUpcoming(upcoming)
        };
    }
    public async Task<DashboardDto> BuildFinanceAsync(CancellationToken cancellationToken = default)
    {
        var totals = await repository.GetFinanceTotalsAsync(cancellationToken);
        var byMethod = await repository.GetPaymentsByMethodAsync(cancellationToken);
        var outstanding = await repository.GetOutstandingByCategoryAsync(cancellationToken);

        // Collection rate is measured against the collectible amount (billed less scholarships),
        // not against the gross bill. Comparing collected to gross would understate performance
        // for every student holding a bursary.
        var collectible = totals.Billed - totals.Discounted;
        var collectionRate = Percentage(totals.Collected, collectible);

        var tiles = new List<KpiTile>
        {
            new()
            {
                Label = "Billed",
                Value = MoneyFormat.Display(totals.Billed),
                Detail = $"{totals.Discounted:C0} waived in scholarships",
                Tone = "neutral",
                Icon = "▤"
            },
            new()
            {
                Label = "Collected",
                Value = MoneyFormat.Display(totals.Collected),
                Detail = $"{collectionRate:0.#}% of collectible",
                Tone = "success",
                Icon = "✓"
            },
            new()
            {
                Label = "Outstanding",
                Value = MoneyFormat.Display(totals.Outstanding),
                Detail = $"{totals.SheetsOutstanding:N0} unsettled sheets",
                Tone = totals.Outstanding > 0m ? "danger" : "success",
                Icon = "!"
            }
        };

        var charts = new List<ChartModel>
        {
            new()
            {
                Id = "payments-by-method",
                Title = "Payments by method",
                Kind = ChartKind.Doughnut,
                Points = byMethod,
                EmptyMessage = "No payments have been recorded yet."
            },
            new()
            {
                Id = "outstanding-by-year",
                Title = "Outstanding by academic year",
                Kind = ChartKind.Bar,
                Points = outstanding,
                EmptyMessage = "Nothing is outstanding. Every sheet is settled."
            }
        };

        return new DashboardDto
        {
            Kind = DashboardKind.Finance,
            Title = "Finance overview",
            ScopeNote = "Fees, payments and scholarships. No academic records.",
            Tiles = tiles,
            Charts = charts
        };
    }

    /// <summary>
    /// Percentage to one decimal place, returning zero for a zero denominator.
    /// A division by zero here would surface as a 500 on the dashboard, which is the wrong
    /// response to "this teacher has no sections scheduled".
    /// </summary>
    private static decimal Percentage(decimal part, decimal whole)
        => whole <= 0m ? 0m : Math.Round(part * 100m / whole, 1, MidpointRounding.AwayFromZero);

    /// <summary>
    /// Explains that an account holds a role but is not linked to the academic record that role
    /// requires. Returned as a dashboard rather than thrown, so the user sees an actionable
    /// message rather than a correlation id.
    /// </summary>
    private static DashboardDto UnlinkedAccount(string recordName)
        => new()
        {
            Kind = DashboardKind.None,
            Title = "Account not fully set up",
            ScopeNote = $"Your login has a role, but no linked {recordName} record, so there is " +
                        "nothing to show yet. An administrator needs to link your account."
        };

    /// <summary>
    /// Sorts deadlines by time and flags the ones already past. The overdue flag is computed here
    /// rather than in the view so the same definition applies to every list.
    /// </summary>
    private static IReadOnlyList<UpcomingItemDto> OrderUpcoming(IReadOnlyList<UpcomingItemDto> items)
    {
        var now = DateTime.UtcNow;

        return items
            .OrderBy(i => i.DueAt)
            .Take(UpcomingLimit)
            .Select(i => new UpcomingItemDto
            {
                Title = i.Title,
                Subtitle = i.Subtitle,
                DueAt = i.DueAt,
                Kind = i.Kind,
                Url = i.Url,
                IsOverdue = i.DueAt < now
            })
            .ToList();
    }
}


