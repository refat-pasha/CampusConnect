namespace CampusConnect.Tests.Unit.Analytics;

using CampusConnect.Application.DTOs.Analytics;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Services.Analytics;
using FluentAssertions;
using Xunit;

/// <summary>
/// Counts the database round trips one dashboard costs.
/// <para>
/// The roadmap's Phase 16 verification step is "dashboard queries execute a bounded number of
/// round trips". A bound only protects anything if it fails when exceeded, which is what these
/// assertions do: adding one more query to a builder breaks a named test rather than quietly
/// doubling the database load.
/// </para>
/// <para>
/// The limit is loose enough to permit the current design and tight enough to catch an N+1
/// introduced later. Tightening it should be a deliberate act of consolidating queries.
/// </para>
/// </summary>
public class DashboardQueryCountTests
{
    /// <summary>Upper bound on round trips for any single dashboard.</summary>
    private const int MaxQueries = 8;

    private static readonly Guid Id = Guid.Parse("11111111-1111-1111-1111-111111111111");

    [Fact]
    public async Task TheInstitutionDashboard_ShouldIssueAtMostMaxQueries()
    {
        var repository = new CountingDashboardRepository();

        var service = new DashboardService(repository, new FakeCurrentUser { StudentId = Id });

        await service.BuildInstitutionAsync(CancellationToken.None);

        repository.Calls.Should().BeLessThanOrEqualTo(
            MaxQueries,
            "the institution dashboard aggregates several independent counts, one round trip each");
    }

    [Fact]
    public async Task TheStudentDashboard_ShouldIssueAtMostMaxQueries()
    {
        // The student dashboard joins through each session's offering for attendance, so it is the
        // most expensive of the six and the one most worth bounding.
        var repository = new CountingDashboardRepository();

        var service = new DashboardService(repository, new FakeCurrentUser { StudentId = Id });

        await service.BuildStudentAsync(CancellationToken.None);

        repository.Calls.Should().BeLessThanOrEqualTo(MaxQueries);
    }

    [Fact]
    public async Task TheTeacherDashboard_ShouldIssueAtMostMaxQueries()
    {
        var repository = new CountingDashboardRepository();

        var service = new DashboardService(repository, new FakeCurrentUser { TeacherId = Id });

        await service.BuildTeacherAsync(CancellationToken.None);

        repository.Calls.Should().BeLessThanOrEqualTo(MaxQueries);
    }

    [Fact]
    public async Task TheFinanceDashboard_ShouldIssueAtMostMaxQueries()
    {
        var repository = new CountingDashboardRepository();

        var service = new DashboardService(repository, new FakeCurrentUser());

        await service.BuildFinanceAsync(CancellationToken.None);

        repository.Calls.Should().BeLessThanOrEqualTo(MaxQueries);
    }

    [Fact]
    public async Task AnUnlinkedAccount_ShouldIssueNoQueriesAtAll()
    {
        // A role with no linked record must not touch the database to discover that. If this ever
        // queries, an unlinked login becomes a load vector.
        var repository = new CountingDashboardRepository();

        var service = new DashboardService(repository, new FakeCurrentUser());

        var result = await service.BuildStudentAsync(CancellationToken.None);

        repository.Calls.Should().Be(0);
        result.Kind.Should().Be(DashboardKind.None);
    }
    /// <summary>Delegates to canned data and counts how many repository methods were called.</summary>
    private sealed class CountingDashboardRepository : IDashboardRepository
    {
        public int Calls { get; private set; }

        private T Count<T>(T value)
        {
            Calls++;
            return value;
        }

        public Task<InstitutionTotals> GetInstitutionTotalsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Count(new InstitutionTotals(1, 1, 1, 1, 1, 1, 1)));

        public Task<IReadOnlyList<ChartPoint>> GetStudentsByDepartmentAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Count<IReadOnlyList<ChartPoint>>([]));

        public Task<IReadOnlyList<ChartPoint>> GetStudentsByStatusAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Count<IReadOnlyList<ChartPoint>>([]));

        public Task<IReadOnlyList<ChartPoint>> GetStudentsByGenderAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Count<IReadOnlyList<ChartPoint>>([]));

        public Task<IReadOnlyList<ChartPoint>> GetRegistrationTrendAsync(int take, CancellationToken cancellationToken = default)
            => Task.FromResult(Count<IReadOnlyList<ChartPoint>>([]));

        public Task<IReadOnlyList<ChartPoint>> GetGradeDistributionAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Count<IReadOnlyList<ChartPoint>>([]));

        public Task<ResultPublicationCounts> GetResultPublicationCountsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Count(new ResultPublicationCounts(0, 0, 0)));

        public Task<DepartmentTotals> GetDepartmentTotalsAsync(Guid departmentId, CancellationToken cancellationToken = default)
            => Task.FromResult(Count(new DepartmentTotals(0, 0, 0, 0, 0)));

        public Task<IReadOnlyList<ChartPoint>> GetDepartmentStudentsByProgramAsync(Guid departmentId, CancellationToken cancellationToken = default)
            => Task.FromResult(Count<IReadOnlyList<ChartPoint>>([]));

        public Task<TeacherTotals> GetTeacherTotalsAsync(Guid teacherId, CancellationToken cancellationToken = default)
            => Task.FromResult(Count(new TeacherTotals(0, 0, 0, 0, 0)));

        public Task<IReadOnlyList<ChartPoint>> GetTeacherWorkloadAsync(Guid teacherId, CancellationToken cancellationToken = default)
            => Task.FromResult(Count<IReadOnlyList<ChartPoint>>([]));

        public Task<IReadOnlyList<UpcomingItemDto>> GetTeacherUpcomingAsync(Guid teacherId, int take, CancellationToken cancellationToken = default)
            => Task.FromResult(Count<IReadOnlyList<UpcomingItemDto>>([]));

        public Task<StudentTotals?> GetStudentTotalsAsync(Guid studentId, CancellationToken cancellationToken = default)
            => Task.FromResult(Count<StudentTotals?>(
                new StudentTotals(0m, null, 0, 0, 0, 0, 0, 0m, 0m)));

        public Task<IReadOnlyList<ChartPoint>> GetStudentAttendanceByCourseAsync(Guid studentId, CancellationToken cancellationToken = default)
            => Task.FromResult(Count<IReadOnlyList<ChartPoint>>([]));

        public Task<IReadOnlyList<ChartPoint>> GetStudentGradeDistributionAsync(Guid studentId, CancellationToken cancellationToken = default)
            => Task.FromResult(Count<IReadOnlyList<ChartPoint>>([]));

        public Task<IReadOnlyList<UpcomingItemDto>> GetStudentUpcomingAsync(Guid studentId, int take, CancellationToken cancellationToken = default)
            => Task.FromResult(Count<IReadOnlyList<UpcomingItemDto>>([]));

        public Task<FinanceTotals> GetFinanceTotalsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Count(new FinanceTotals(0m, 0m, 0m, 0m, 0)));

        public Task<IReadOnlyList<ChartPoint>> GetPaymentsByMethodAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Count<IReadOnlyList<ChartPoint>>([]));

        public Task<IReadOnlyList<ChartPoint>> GetOutstandingByCategoryAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(Count<IReadOnlyList<ChartPoint>>([]));
    }
}
