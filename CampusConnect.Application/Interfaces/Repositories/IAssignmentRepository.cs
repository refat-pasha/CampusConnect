namespace CampusConnect.Application.Interfaces.Repositories;

using CampusConnect.Application.DTOs.Assignments;

/// <summary>
/// Assignment and submission queries that need EF projections. File bytes are handled by
/// <c>IFileStorage</c>, so nothing here touches disk.
/// </summary>
public interface IAssignmentRepository
{
    /// <summary>Assignments a teacher set for an offering, newest deadline last.</summary>
    Task<IReadOnlyList<AssignmentDto>> GetTeacherAssignmentsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default);

    /// <summary>One assignment with its offering details.</summary>
    Task<AssignmentDto?> GetAssignmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default);

    /// <summary>Creates or updates an assignment.</summary>
    Task<Guid> SaveAssignmentAsync(
        AssignmentWriteModel model,
        CancellationToken cancellationToken = default);

    /// <summary>Soft deletes an assignment.</summary>
    Task<bool> DeleteAssignmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default);

    /// <summary>Registers or replaces one student's submission for an assignment.</summary>
    Task<Guid> SaveSubmissionAsync(
        SubmissionWriteModel model,
        CancellationToken cancellationToken = default);

    /// <summary>The grading rows for one assignment, including students who have not submitted.</summary>
    Task<IReadOnlyList<SubmissionRowDto>> GetSubmissionsAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default);

    /// <summary>Records marks against one submission.</summary>
    Task<bool> GradeSubmissionAsync(
        Guid submissionId,
        decimal marksAwarded,
        string? feedback,
        Guid graderId,
        CancellationToken cancellationToken = default);

    /// <summary>A student's assignments, joined to their own submission state.</summary>
    Task<IReadOnlyList<StudentAssignmentDto>> GetStudentAssignmentsAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    /// <summary>Stored file name for a submission, used to authorize a download.</summary>
    Task<SubmissionFileSnapshot?> GetSubmissionFileAsync(
        Guid submissionId,
        CancellationToken cancellationToken = default);

    /// <summary>Stored file name for an assignment attachment.</summary>
    Task<AssignmentFileSnapshot?> GetAssignmentAttachmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// True when the student holds an active registration for the assignment's offering.
    /// Submissions are gated on this rather than trusting the route.
    /// </summary>
    Task<bool> IsStudentEnrolledAsync(
        Guid studentId,
        Guid assignmentId,
        CancellationToken cancellationToken = default);

    /// <summary>True when the teacher owns the assignment's offering.</summary>
    Task<bool> IsTeacherOwnerAsync(
        Guid teacherId,
        Guid assignmentId,
        CancellationToken cancellationToken = default);

    /// <summary>True when the teacher owns the given offering, for a brand-new assignment.</summary>
    Task<bool> IsTeacherOwnerOfOfferingAsync(
        Guid teacherId,
        Guid offeringId,
        CancellationToken cancellationToken = default);

    /// <summary>The assignment a submission belongs to, used to authorize grading.</summary>
    Task<Guid?> GetAssignmentIdForSubmissionAsync(
        Guid submissionId,
        CancellationToken cancellationToken = default);

    /// <summary>Current status of one submission, fed to the grading policy.</summary>
    Task<Domain.Enums.SubmissionStatus?> GetSubmissionStatusAsync(
        Guid submissionId,
        CancellationToken cancellationToken = default);

    /// <summary>A student's own submission for an assignment, if one exists.</summary>
    Task<SubmissionSnapshot?> GetSubmissionForStudentAsync(
        Guid studentId,
        Guid assignmentId,
        CancellationToken cancellationToken = default);

    /// <summary>Every offering a teacher owns, for the assignment form's picker.</summary>
    Task<IReadOnlyList<AssignmentOfferingOption>> GetTeacherOfferingsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default);
}

/// <summary>A submission, used to decide whether a re-submission updates or inserts.</summary>
public sealed record SubmissionSnapshot(Guid Id, Domain.Enums.SubmissionStatus Status, string StoredFileName);

/// <summary>An offering a teacher owns, for the assignment form's picker.</summary>
public sealed record AssignmentOfferingOption(
    Guid Id,
    string CourseCode,
    string CourseTitle,
    string SectionCode,
    int EnrolledCount);

/// <summary>Entity-shaped payload for persisting an assignment.</summary>
public sealed class AssignmentWriteModel
{
    public Guid? Id { get; set; }
    public Guid OfferingId { get; set; }
    public string Title { get; set; } = null!;
    public string? Description { get; set; }
    public DateTime DueAt { get; set; }
    public decimal MaxMarks { get; set; }
    public bool AllowsLateSubmission { get; set; }
    public bool IsGraded { get; set; }
    public bool IsPublished { get; set; }
    public string? AttachmentStoredFileName { get; set; }
    public string? AttachmentOriginalFileName { get; set; }
}

/// <summary>Entity-shaped payload for persisting a submission.</summary>
public sealed class SubmissionWriteModel
{
    public Guid AssignmentId { get; set; }
    public Guid StudentId { get; set; }
    public string StoredFileName { get; set; } = null!;
    public string OriginalFileName { get; set; } = null!;
    public string ContentType { get; set; } = "application/octet-stream";
    public long SizeInBytes { get; set; }
    public DateTime SubmittedAt { get; set; }
    public Domain.Enums.SubmissionStatus Status { get; set; }
}

/// <summary>File metadata for a submission download.</summary>
public sealed record SubmissionFileSnapshot(
    Guid SubmissionId,
    Guid StudentId,
    Guid AssignmentId,
    string StoredFileName,
    string OriginalFileName,
    string ContentType);

/// <summary>File metadata for an assignment attachment download.</summary>
public sealed record AssignmentFileSnapshot(
    Guid AssignmentId,
    Guid OfferingId,
    string? StoredFileName,
    string? OriginalFileName,
    string ContentType);