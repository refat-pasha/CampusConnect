namespace CampusConnect.Tests.Unit.Analytics;

using CampusConnect.Application.DTOs.Analytics;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Services.Analytics;
using FluentAssertions;
using Xunit;

/// <summary>
/// A repository stub that records which ids it was asked about and returns canned data.
/// Hand-written rather than mocked so the assertions read as statements about the service's
/// behaviour rather than about call syntax.
/// </summary>
internal sealed class FakeDashboardRepository : IDashboardRepository
{
    public Guid? LastDepartmentId { get; private set; }

    public Guid? LastTeacherId { get; private set; }

    public Guid? LastStudentId { get; private set; }

    public StudentTotals? StudentTotals { get; set; } =
        new(15m, 3.42m, 5, 40, 34, 2, 1, 1200m, 3800m);

    public FinanceTotals FinanceTotals { get; set; } = new(10_000m, 1_000m, 7_000m, 2_000m, 4);

    public InstitutionTotals InstitutionTotals { get; set; } =
        new(500, 480, 60, 58, 120, 90, 4_200);

    public ResultPublicationCounts Publication { get; set; } = new(300, 240, 60);

    public DepartmentTotals DepartmentTotals { get; set; } = new(120, 12, 30, 22, 900);

    public TeacherTotals TeacherTotals { get; set; } = new(4, 130, 7, 40, 44);

    // ---- Institution ----

    public Task<InstitutionTotals> GetInstitutionTotalsAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(InstitutionTotals);

    public Task<IReadOnlyList<ChartPoint>> GetStudentsByDepartmentAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ChartPoint>>(
            [new ChartPoint { Label = "Computer Science", Value = 200 }]);

    public Task<IReadOnlyList<ChartPoint>> GetStudentsByStatusAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ChartPoint>>(
            [new ChartPoint { Label = "Active", Value = 480 }]);

    public Task<IReadOnlyList<ChartPoint>> GetStudentsByGenderAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ChartPoint>>(
            [new ChartPoint { Label = "Female", Value = 260 }]);

    public Task<IReadOnlyList<ChartPoint>> GetRegistrationTrendAsync(int take, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ChartPoint>>(
            [new ChartPoint { Label = "Spring 2026", Value = 4_200 }]);

    public Task<IReadOnlyList<ChartPoint>> GetGradeDistributionAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ChartPoint>>(
            [new ChartPoint { Label = "A", Value = 90 }]);

    public Task<ResultPublicationCounts> GetResultPublicationCountsAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(Publication);

    // ---- Department ----

    public Task<DepartmentTotals> GetDepartmentTotalsAsync(Guid departmentId, CancellationToken cancellationToken = default)
    {
        LastDepartmentId = departmentId;
        return Task.FromResult(DepartmentTotals);
    }

    public Task<IReadOnlyList<ChartPoint>> GetDepartmentStudentsByProgramAsync(Guid departmentId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ChartPoint>>(
            [new ChartPoint { Label = "BSc CS", Value = 90 }]);
    // ---- Teacher ----

    public Task<TeacherTotals> GetTeacherTotalsAsync(Guid teacherId, CancellationToken cancellationToken = default)
    {
        LastTeacherId = teacherId;
        return Task.FromResult(TeacherTotals);
    }

    public Task<IReadOnlyList<ChartPoint>> GetTeacherWorkloadAsync(Guid teacherId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ChartPoint>>(
            [new ChartPoint { Label = "CS301 · A", Value = 40 }]);

    public Task<IReadOnlyList<UpcomingItemDto>> GetTeacherUpcomingAsync(Guid teacherId, int take, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<UpcomingItemDto>>([]);

    // ---- Student ----

    public Task<StudentTotals?> GetStudentTotalsAsync(Guid studentId, CancellationToken cancellationToken = default)
    {
        LastStudentId = studentId;
        return Task.FromResult(StudentTotals);
    }

    public Task<IReadOnlyList<ChartPoint>> GetStudentAttendanceByCourseAsync(Guid studentId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ChartPoint>>(
            [new ChartPoint { Label = "CS301 · A", Value = 20, SecondaryValue = 17 }]);

    public Task<IReadOnlyList<ChartPoint>> GetStudentGradeDistributionAsync(Guid studentId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ChartPoint>>(
            [new ChartPoint { Label = "A", Value = 3 }]);

    public Task<IReadOnlyList<UpcomingItemDto>> GetStudentUpcomingAsync(Guid studentId, int take, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<UpcomingItemDto>>(
        [
            new()
            {
                Title = "Lab report",
                Subtitle = "CS301",
                DueAt = DateTime.UtcNow.AddDays(3),
                Kind = "Assignment"
            }
        ]);

    // ---- Finance ----

    public Task<FinanceTotals> GetFinanceTotalsAsync(CancellationToken cancellationToken = default)
        => Task.FromResult(FinanceTotals);

    public Task<IReadOnlyList<ChartPoint>> GetPaymentsByMethodAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ChartPoint>>(
            [new ChartPoint { Label = "BankTransfer", Value = 5_000m }]);

    public Task<IReadOnlyList<ChartPoint>> GetOutstandingByCategoryAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ChartPoint>>(
            [new ChartPoint { Label = "2026", Value = 2_000m }]);
}

/// <summary>An <see cref="ICurrentUser"/> whose claims are supplied by the test.</summary>
internal sealed class FakeCurrentUser : ICurrentUser
{
    public Guid? StudentId { get; init; }

    public Guid? TeacherId { get; init; }

    public Guid? DepartmentId { get; init; }

    public Guid? UserId { get; init; }

    public string? UserName => "test";

    public string? Email => "test@example.edu";

    public bool IsAuthenticated => true;

    public IReadOnlyCollection<string> Roles { get; init; } = [];

    public bool IsInRole(string role) => Roles.Contains(role);

    public Guid GetRequiredUserId() => UserId ?? throw new InvalidOperationException("No user id.");
}
/// <summary>
/// Dashboard assembly. The cases that matter are the scope ones: a dashboard that reads the
/// wrong student's record is worse than one that fails to render, because it looks entirely
/// plausible.
/// </summary>
public class DashboardServiceTests
{
    private static readonly Guid StudentRecordId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid TeacherRecordId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly Guid DepartmentRecordId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static (DashboardService Service, FakeDashboardRepository Repo) Build(
        Guid? studentId = null,
        Guid? teacherId = null,
        Guid? departmentId = null)
    {
        var repo = new FakeDashboardRepository();

        var user = new FakeCurrentUser
        {
            StudentId = studentId,
            TeacherId = teacherId,
            DepartmentId = departmentId
        };

        return (new DashboardService(repo, user), repo);
    }

    [Fact]
    public async Task BuildStudentAsync_ShouldScopeToTheClaimedStudentId()
    {
        var (service, repo) = Build(studentId: StudentRecordId);

        await service.BuildStudentAsync(CancellationToken.None);

        // The whole point of claim scoping: the id came from the token, and it is the only
        // student whose record may be read.
        repo.LastStudentId.Should().Be(StudentRecordId);
    }

    [Fact]
    public async Task BuildTeacherAsync_ShouldScopeToTheClaimedTeacherId()
    {
        var (service, repo) = Build(teacherId: TeacherRecordId);

        await service.BuildTeacherAsync(CancellationToken.None);

        repo.LastTeacherId.Should().Be(TeacherRecordId);
    }

    [Fact]
    public async Task BuildDepartmentAsync_ShouldScopeToTheClaimedDepartmentId()
    {
        var (service, repo) = Build(departmentId: DepartmentRecordId);

        await service.BuildDepartmentAsync(CancellationToken.None);

        repo.LastDepartmentId.Should().Be(DepartmentRecordId);
    }

    [Fact]
    public async Task BuildStudentAsync_WithoutAStudentClaim_ShouldNotQueryAndShouldExplain()
    {
        var (service, repo) = Build(studentId: null);

        var result = await service.BuildStudentAsync(CancellationToken.None);

        // No id means no data may be read at all. Rendering an empty dashboard instead would
        // imply the student genuinely has no courses.
        repo.LastStudentId.Should().BeNull();
        result.Kind.Should().Be(DashboardKind.None);
        result.ScopeNote.Should().Contain("no linked student record");
    }

    [Fact]
    public async Task BuildStudentAsync_WhenNoStudentRecordExists_ShouldReportUnlinkedNotZeroed()
    {
        var (service, repo) = Build(studentId: StudentRecordId);
        repo.StudentTotals = null;

        var result = await service.BuildStudentAsync(CancellationToken.None);

        result.Kind.Should().Be(DashboardKind.None);
    }
    [Fact]
    public async Task BuildStudentAsync_ShouldTreatLateAsAttended()
    {
        var (service, repo) = Build(studentId: StudentRecordId);

        // 34 present + 2 late out of 40 held. Counting late as absent would report 85%
        // instead of the correct 90%.
        repo.StudentTotals = new StudentTotals(
            15m, 3.42m, 5, 40, 34, 2, 1, 0m, 5_000m);

        var result = await service.BuildStudentAsync(CancellationToken.None);

        result.Tiles.Single(t => t.Label == "Attendance").Value.Should().Be("90%");
    }

    [Fact]
    public async Task BuildStudentAsync_WithNoRecordedSessions_ShouldNotDivideByZero()
    {
        var (service, repo) = Build(studentId: StudentRecordId);

        repo.StudentTotals = new StudentTotals(
            15m, 3.42m, 5, 0, 0, 0, 0, 0m, 0m);

        var result = await service.BuildStudentAsync(CancellationToken.None);

        // A division by zero here would surface as a 500 on the student's home page.
        var attendance = result.Tiles.Single(t => t.Label == "Attendance");

        attendance.Value.Should().Be("—");
        attendance.Tone.Should().Be("neutral");
    }

    [Fact]
    public async Task BuildStudentAsync_WithoutPublishedResults_ShouldShowADashNotZeroCgpa()
    {
        var (service, repo) = Build(studentId: StudentRecordId);

        repo.StudentTotals = new StudentTotals(15m, null, 5, 40, 34, 2, 1, 0m, 0m);

        var result = await service.BuildStudentAsync(CancellationToken.None);

        // 0.00 would read as a failing average; a student with no results has no average.
        result.Tiles.Single(t => t.Label == "CGPA").Value.Should().Be("—");
    }

    [Fact]
    public async Task BuildStudentAsync_ShouldTurnTheAttendanceTileRedBelowTheThreshold()
    {
        var (service, repo) = Build(studentId: StudentRecordId);

        // 60% is under the 75% eligibility threshold the attendance policy applies.
        repo.StudentTotals = new StudentTotals(
            15m, 3.42m, 5, 40, 24, 0, 1, 0m, 0m);

        var result = await service.BuildStudentAsync(CancellationToken.None);

        result.Tiles.Single(t => t.Label == "Attendance").Tone.Should().Be("danger");
    }

    [Fact]
    public async Task BuildStudentAsync_WithAPaidFeeSheet_ShouldReportNoBalance()
    {
        var (service, repo) = Build(studentId: StudentRecordId);

        repo.StudentTotals = new StudentTotals(
            15m, 3.42m, 5, 40, 34, 2, 1, 0m, 5_000m);

        var result = await service.BuildStudentAsync(CancellationToken.None);

        var fee = result.Tiles.Single(t => t.Label == "Fee balance");

        fee.Tone.Should().Be("success");
        fee.Detail.Should().Be("nothing outstanding");
    }

    [Fact]
    public async Task BuildTeacherAsync_ShouldComputeAttendanceCompletionPercentage()
    {
        var (service, _) = Build(teacherId: TeacherRecordId);

        // 40 of 44 expected sessions recorded.
        var result = await service.BuildTeacherAsync(CancellationToken.None);

        result.Tiles.Single(t => t.Label == "Attendance recorded").Value.Should().Be("90.9%");
    }

    [Fact]
    public async Task BuildTeacherAsync_WithNothingToGrade_ShouldUseTheSuccessTone()
    {
        var (service, repo) = Build(teacherId: TeacherRecordId);

        repo.TeacherTotals = new TeacherTotals(4, 130, 0, 40, 44);

        var result = await service.BuildTeacherAsync(CancellationToken.None);

        result.Tiles.Single(t => t.Label == "Awaiting grading").Tone.Should().Be("success");
    }

    [Fact]
    public async Task BuildTeacherAsync_WithoutAClaim_ShouldNotQueryAndShouldExplain()
    {
        var (service, repo) = Build(teacherId: null);

        var result = await service.BuildTeacherAsync(CancellationToken.None);

        repo.LastTeacherId.Should().BeNull();
        result.Kind.Should().Be(DashboardKind.None);
    }

    [Fact]
    public async Task BuildDepartmentAsync_WithoutAClaim_ShouldNotQueryAndShouldExplain()
    {
        var (service, repo) = Build(departmentId: null);

        var result = await service.BuildDepartmentAsync(CancellationToken.None);

        repo.LastDepartmentId.Should().BeNull();
        result.Kind.Should().Be(DashboardKind.None);
    }
    [Fact]
    public async Task BuildFinanceAsync_ShouldMeasureCollectionAgainstTheCollectibleAmount()
    {
        var (service, repo) = Build();

        // Billed 10,000 less 1,000 waived = 9,000 collectible; 7,000 collected = 77.8%.
        // Measuring against the gross bill would report 70% and understate performance for
        // every scholarship holder.
        repo.FinanceTotals = new FinanceTotals(10_000m, 1_000m, 7_000m, 2_000m, 4);

        var result = await service.BuildFinanceAsync(CancellationToken.None);

        var collected = result.Tiles.Single(t => t.Label == "Collected");

        // The tile's value is the money collected; the rate against the collectible amount is
        // carried in the supporting line.
        collected.Value.Should().StartWith("$7,000");
        collected.Detail.Should().StartWith("77.8%");
    }

    [Fact]
    public async Task BuildFinanceAsync_WhenEverythingIsSettled_ShouldNotWarn()
    {
        var (service, repo) = Build();

        repo.FinanceTotals = new FinanceTotals(10_000m, 0m, 10_000m, 0m, 0);

        var result = await service.BuildFinanceAsync(CancellationToken.None);

        result.Tiles.Single(t => t.Label == "Outstanding").Tone.Should().Be("success");
    }

    [Fact]
    public async Task BuildRegistrarAsync_WithABacklog_ShouldWarnOnThePendingTile()
    {
        var (service, repo) = Build();

        repo.Publication = new ResultPublicationCounts(300, 240, 60);

        var result = await service.BuildRegistrarAsync(CancellationToken.None);

        result.Tiles.Single(t => t.Label == "Awaiting publication").Tone.Should().Be("warning");
    }

    [Fact]
    public async Task BuildRegistrarAsync_WhenEverythingIsPublished_ShouldReportFullRelease()
    {
        var (service, repo) = Build();

        repo.Publication = new ResultPublicationCounts(300, 300, 0);

        var result = await service.BuildRegistrarAsync(CancellationToken.None);

        var published = result.Tiles.Single(t => t.Label == "Results published");

        published.Value.Should().Be("100%");
        published.Tone.Should().Be("success");
    }

    [Fact]
    public async Task EveryDashboard_ShouldCarryTheCorrectKind()
    {
        var student = Build(studentId: StudentRecordId);
        var teacher = Build(teacherId: TeacherRecordId);
        var dept = Build(departmentId: DepartmentRecordId);
        var plain = Build();

        (await student.Service.BuildStudentAsync(CancellationToken.None))
            .Kind.Should().Be(DashboardKind.Student);

        (await teacher.Service.BuildTeacherAsync(CancellationToken.None))
            .Kind.Should().Be(DashboardKind.Teacher);

        (await dept.Service.BuildDepartmentAsync(CancellationToken.None))
            .Kind.Should().Be(DashboardKind.Department);

        (await plain.Service.BuildInstitutionAsync(CancellationToken.None))
            .Kind.Should().Be(DashboardKind.Institution);

        (await plain.Service.BuildRegistrarAsync(CancellationToken.None))
            .Kind.Should().Be(DashboardKind.Registrar);

        (await plain.Service.BuildFinanceAsync(CancellationToken.None))
            .Kind.Should().Be(DashboardKind.Finance);
    }

    [Fact]
    public async Task UpcomingItems_ShouldBeSortedByDeadline()
    {
        var service = new DashboardService(
            new FakeDashboardRepository(),
            new FakeCurrentUser { StudentId = StudentRecordId });

        var result = await service.BuildStudentAsync(CancellationToken.None);

        result.Upcoming.Should().BeInAscendingOrder(i => i.DueAt);
    }

    [Fact]
    public async Task Charts_ShouldNeverCarryAnEmptySeriesWithoutAMessage()
    {
        var service = new DashboardService(new FakeDashboardRepository(), new FakeCurrentUser());

        var result = await service.BuildInstitutionAsync(CancellationToken.None);

        // An empty chart with no message would render as a blank grid with no explanation.
        result.Charts.Should().OnlyContain(c => !c.IsEmpty || !string.IsNullOrWhiteSpace(c.EmptyMessage));
    }

    [Fact]
    public async Task ChartIds_ShouldBeUniqueWithinADashboard()
    {
        var service = new DashboardService(new FakeDashboardRepository(), new FakeCurrentUser());

        var result = await service.BuildInstitutionAsync(CancellationToken.None);

        // The script binds by id, so a duplicate would leave one canvas permanently blank.
        result.Charts.Select(c => c.Id).Should().OnlyHaveUniqueItems();
    }
}
