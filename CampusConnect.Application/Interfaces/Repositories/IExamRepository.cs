namespace CampusConnect.Application.Interfaces.Repositories;

using CampusConnect.Application.DTOs.Exams;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

/// <summary>Exam and result queries resolved as SQL projections inside the data layer.</summary>
public interface IExamRepository
{
    /// <summary>Exams a teacher owns, soonest first.</summary>
    Task<IReadOnlyList<ExamDto>> GetTeacherExamsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default);

    /// <summary>One exam with offering, room and invigilator details.</summary>
    Task<ExamDto?> GetExamAsync(Guid examId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The offering an existing exam belongs to, or null when the exam does not exist.
    /// <para>
    /// Used to verify ownership on the edit path. An edit request carries two client-supplied
    /// ids — the exam being changed and the offering it claims to belong to — and only the
    /// stored offering can be trusted.
    /// </para>
    /// </summary>
    Task<Guid?> GetExamOfferingIdAsync(Guid examId, CancellationToken cancellationToken = default);

    /// <summary>Creates or persists an exam.</summary>
    Task<Guid> SaveExamAsync(ExamWriteModel model, CancellationToken cancellationToken = default);

    /// <summary>Every scheduled exam, for room and invigilator conflict detection.</summary>
    Task<IReadOnlyList<ExistingExamSlotRecord>> GetAllExamSlotsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Options for the exam form's offering, room and invigilator pickers.</summary>
    Task<ExamOptionSet> GetExamOptionsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default);

    /// <summary>Published exams for a student, with their eligibility resolved.</summary>
    Task<IReadOnlyList<StudentExamDto>> GetStudentExamsAsync(
        Guid studentId,
        decimal minimumAttendancePercentage,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The identity account ids behind a set of student records, for notification fan-out.
    /// </summary>
    Task<IReadOnlyDictionary<Guid, Guid>> GetUserIdsForStudentsAsync(
        IReadOnlyCollection<Guid> studentIds,
        CancellationToken cancellationToken = default);

    /// <summary>The mark-entry grid for one offering.</summary>
    Task<ResultEntryDto?> GetResultGridAsync(
        Guid offeringId,
        CancellationToken cancellationToken = default);

    /// <summary>Saves a whole mark-entry grid in one transaction.</summary>
    Task<bool> SaveResultsAsync(
        IReadOnlyList<ResultWriteModel> models,
        CancellationToken cancellationToken = default);

    /// <summary>Publishes every pending result for an offering.</summary>
    Task<int> PublishResultsAsync(
        Guid offeringId,
        Guid publisherId,
        CancellationToken cancellationToken = default);

    /// <summary>A student's full transcript, newest semester first.</summary>
    Task<TranscriptDto?> GetTranscriptAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    /// <summary>The active grading scale's bands, as plain values for the engine.</summary>
    Task<ActiveGradeScale?> GetActiveGradeScaleAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Every section that has results, for the registrar's publication queue.
    /// </summary>
    /// <remarks>
    /// The registrar needs this in their own right, not as a by-product of a teacher's mark
    /// grid: that grid is owner-scoped and refuses to load for anyone but the section's
    /// teacher, which left the publish action with no reachable page for the one role whose
    /// entire job is publishing.
    /// </remarks>
    Task<IReadOnlyList<PublicationQueueRowDto>> GetPublicationQueueAsync(
        CancellationToken cancellationToken = default);

    /// <summary>Publishes one section's pending results and returns the count released.</summary>
    Task<Result<int>> PublishSectionAsync(
        Guid offeringId,
        Guid publisherId,
        CancellationToken cancellationToken = default);

    /// <summary>True when the teacher owns the offering, checked on every mark write.</summary>
    Task<bool> IsTeacherOwnerOfOfferingAsync(
        Guid teacherId,
        Guid offeringId,
        CancellationToken cancellationToken = default);
}

/// <summary>One section in the registrar's publication queue.</summary>
public sealed class PublicationQueueRowDto
{
    public Guid OfferingId { get; init; }
    public string CourseCode { get; init; } = string.Empty;
    public string CourseTitle { get; init; } = string.Empty;
    public string SectionCode { get; init; } = string.Empty;
    public string TeacherName { get; init; } = string.Empty;
    public int StudentCount { get; init; }
    public int PendingCount { get; init; }
    public int PublishedCount { get; init; }
}

/// <summary>An exam as stored, for conflict detection.</summary>
public sealed record ExistingExamSlotRecord(
    Guid ExamId,
    string Title,
    DateTime StartsAt,
    DateTime EndsAt,
    Guid? ClassroomId,
    Guid? InvigilatorId);

/// <summary>Pickers for the exam form.</summary>
public sealed record ExamOptionSet(
    IReadOnlyList<OfferingPick> Offerings,
    IReadOnlyList<RoomPick> Rooms,
    IReadOnlyList<TeacherPick> Invigilators);

public sealed record OfferingPick(Guid Id, string CourseCode, string CourseTitle, string SectionCode);
public sealed record RoomPick(Guid Id, string Code, int Capacity);
public sealed record TeacherPick(Guid Id, string Name);

/// <summary>The active grading scale and its bands.</summary>
public sealed record ActiveGradeScale(Guid Id, string Name, IReadOnlyList<BandPick> Bands);

public sealed record BandPick(
    string Letter,
    decimal MinPercentage,
    decimal MaxPercentage,
    decimal GradePoint,
    bool IsPass);

/// <summary>Entity-shaped payload for persisting an exam.</summary>
public sealed class ExamWriteModel
{
    public Guid? Id { get; set; }
    public Guid OfferingId { get; set; }
    public string Title { get; set; } = null!;
    public ExamType ExamType { get; set; }
    public DateTime StartsAt { get; set; }
    public DateTime EndsAt { get; set; }
    public Guid? ClassroomId { get; set; }
    public Guid? InvigilatorId { get; set; }
    public bool RequiresAttendanceEligibility { get; set; }
    public ExamStatus Status { get; set; }
    public string? Notes { get; set; }
}

/// <summary>Entity-shaped payload for persisting one student's marks.</summary>
public sealed class ResultWriteModel
{
    /// <summary>
    /// The existing result row. Non-nullable because a write always originates from a
    /// mark-entry grid row, which by definition already has a result.
    /// </summary>
    public Guid Id { get; set; }
    public Guid OfferingId { get; set; }
    public Guid StudentId { get; set; }
    public decimal AttendanceMarks { get; set; }
    public decimal AssignmentMarks { get; set; }
    public decimal MidtermMarks { get; set; }
    public decimal FinalMarks { get; set; }
    public decimal AttendanceOutOf { get; set; }
    public decimal AssignmentOutOf { get; set; }
    public decimal MidtermOutOf { get; set; }
    public decimal FinalOutOf { get; set; }
    public decimal TotalPercentage { get; set; }
    public string? LetterGrade { get; set; }
    public decimal? GradePoint { get; set; }
    public Guid? GradeScaleId { get; set; }
    public ResultStatus Status { get; set; }
    public string? Remarks { get; set; }
}