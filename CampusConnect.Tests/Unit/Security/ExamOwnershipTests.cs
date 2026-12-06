namespace CampusConnect.Tests.Unit.Security;

using CampusConnect.Application.DTOs.Exams;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Services.Exams;
using CampusConnect.Domain.Common;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

/// <summary>
/// Guards the exam edit path against cross-section modification.
/// <para>
/// The request carries two client-supplied ids: the exam being changed and the offering it
/// claims to belong to. The original code validated only the second, so a teacher who owned
/// *any* section could retitle, reschedule, cancel or publish an exam belonging to a section
/// they do not teach. These tests pin the check to the exam's own stored offering.
/// </para>
/// </summary>
public class ExamOwnershipTests
{
    private static readonly Guid OwnedOffering = Guid.NewGuid();
    private static readonly Guid ForeignOffering = Guid.NewGuid();
    private static readonly Guid TeacherId = Guid.NewGuid();
    private static readonly Guid ExistingExamId = Guid.NewGuid();

    /// <summary>
    /// A hand-written stub rather than a mocking framework, matching the rest of this suite:
    /// the assertions then read as statements about behaviour.
    /// </summary>
    private sealed class StubExams : IExamRepository
    {
        public Guid? StoredOfferingId { get; init; } = ForeignOffering;

        public bool Saved { get; private set; }

        public Task<bool> IsTeacherOwnerOfOfferingAsync(
            Guid teacherId, Guid offeringId, CancellationToken cancellationToken = default)
            => Task.FromResult(teacherId == TeacherId && offeringId == OwnedOffering);

        public Task<Guid?> GetExamOfferingIdAsync(
            Guid examId, CancellationToken cancellationToken = default)
            => Task.FromResult(examId == ExistingExamId ? StoredOfferingId : null);

        public Task<IReadOnlyList<ExistingExamSlotRecord>> GetAllExamSlotsAsync(
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ExistingExamSlotRecord>>([]);

        public Task<Guid> SaveExamAsync(ExamWriteModel model, CancellationToken cancellationToken = default)
        {
            Saved = true;
            return Task.FromResult(model.Id ?? Guid.NewGuid());
        }

        // Everything below is unreachable from the code under test.
        public Task<IReadOnlyList<ExamDto>> GetTeacherExamsAsync(Guid teacherId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<ExamDto?> GetExamAsync(Guid examId, CancellationToken cancellationToken = default)
            => Task.FromResult<ExamDto?>(Saved
                ? new ExamDto { Id = examId, Title = "Final Examination" }
                : null);

        public Task<ExamOptionSet> GetExamOptionsAsync(Guid teacherId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<StudentExamDto>> GetStudentExamsAsync(Guid studentId, decimal minimumAttendancePercentage, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyDictionary<Guid, Guid>> GetUserIdsForStudentsAsync(IReadOnlyCollection<Guid> studentIds, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<ResultEntryDto?> GetResultGridAsync(Guid offeringId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<bool> SaveResultsAsync(IReadOnlyList<ResultWriteModel> writes, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<int> PublishResultsAsync(Guid offeringId, Guid publisherId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<TranscriptDto?> GetTranscriptAsync(Guid studentId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<ActiveGradeScale?> GetActiveGradeScaleAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<PublicationQueueRowDto>> GetPublicationQueueAsync(CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task<Result<int>> PublishSectionAsync(Guid offeringId, Guid publisherId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private static ExamFormDto Form(Guid? id, Guid offeringId) => new()
    {
        Id = id,
        OfferingId = offeringId,
        Title = "Final Examination",
        StartsAt = new DateTime(2026, 12, 20, 9, 0, 0, DateTimeKind.Utc),
        EndsAt = new DateTime(2026, 12, 20, 11, 0, 0, DateTimeKind.Utc)
    };

    [Fact]
    public async Task EditingAnExamFromAnotherSection_ShouldBeForbidden()
    {
        var stub = new StubExams { StoredOfferingId = ForeignOffering };
        var service = new ExamService(stub, Microsoft.Extensions.Options.Options.Create(new CampusConnect.Application.Options.AttendancePolicyOptions()), NullLogger<ExamService>.Instance);

        // Form claims the teacher's own offering, but the exam actually belongs to another one.
        var result = await service.SaveExamAsync(
            TeacherId,
            Form(ExistingExamId, OwnedOffering));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("not_exam_owner");
        stub.Saved.Should().BeFalse("a rejected edit must not reach the write path");
    }

    [Fact]
    public async Task EditingAnExamWhoseOfferingDoesNotMatchTheForm_ShouldBeForbidden()
    {
        var stub = new StubExams { StoredOfferingId = OwnedOffering };
        var service = new ExamService(stub, Microsoft.Extensions.Options.Options.Create(new CampusConnect.Application.Options.AttendancePolicyOptions()), NullLogger<ExamService>.Instance);

        var result = await service.SaveExamAsync(
            TeacherId,
            Form(ExistingExamId, ForeignOffering));

        result.IsFailure.Should().BeTrue();
        stub.Saved.Should().BeFalse();
    }

    [Fact]
    public async Task EditingAMissingExam_ShouldBeNotFound()
    {
        var stub = new StubExams();
        var service = new ExamService(stub, Microsoft.Extensions.Options.Options.Create(new CampusConnect.Application.Options.AttendancePolicyOptions()), NullLogger<ExamService>.Instance);

        var result = await service.SaveExamAsync(
            TeacherId,
            Form(Guid.NewGuid(), OwnedOffering));

        result.IsFailure.Should().BeTrue();
        result.Error!.Code.Should().Be("exam_not_found");
    }

    [Fact]
    public async Task EditingAnExamTheTeacherOwns_ShouldSucceed()
    {
        var stub = new StubExams { StoredOfferingId = OwnedOffering };
        var service = new ExamService(stub, Microsoft.Extensions.Options.Options.Create(new CampusConnect.Application.Options.AttendancePolicyOptions()), NullLogger<ExamService>.Instance);

        var result = await service.SaveExamAsync(
            TeacherId,
            Form(ExistingExamId, OwnedOffering));

        result.IsSuccess.Should().BeTrue();
        stub.Saved.Should().BeTrue();
    }
}
