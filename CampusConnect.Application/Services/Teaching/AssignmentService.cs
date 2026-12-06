namespace CampusConnect.Application.Services.Teaching;

using CampusConnect.Application.DTOs.Assignments;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Application.Rules;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;
using Microsoft.Extensions.Logging;

/// <summary>
/// Assignment and submission use cases. Like the other Phase 4-6 services this class holds
/// no deadline or grading rules of its own: it gathers data and delegates every decision to
/// the pure <see cref="SubmissionPolicy"/>.
/// </summary>
public interface IAssignmentService
{
    /// <summary>A teacher's assignments across all their sections.</summary>
    Task<IReadOnlyList<AssignmentDto>> GetTeacherAssignmentsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default);

    /// <summary>Creates or updates an assignment owned by this teacher.</summary>
    Task<Result<AssignmentDto>> SaveAssignmentAsync(
        Guid teacherId,
        AssignmentFormDto form,
        StoredFile? attachment,
        CancellationToken cancellationToken = default);

    Task<Result> DeleteAssignmentAsync(
        Guid teacherId,
        Guid assignmentId,
        CancellationToken cancellationToken = default);

    /// <summary>The grading sheet for one assignment.</summary>
    Task<Result<AssignmentGradingDto>> GetGradingAsync(
        Guid teacherId,
        Guid assignmentId,
        CancellationToken cancellationToken = default);

    /// <summary>Records marks against one submission.</summary>
    Task<Result> GradeAsync(
        Guid teacherId,
        Guid submissionId,
        decimal marksAwarded,
        string? feedback,
        CancellationToken cancellationToken = default);

    /// <summary>A student's assignments with their own submission state.</summary>
    Task<StudentAssignmentListDto> GetStudentAssignmentsAsync(
        Guid studentId,
        CancellationToken cancellationToken = default);

    /// <summary>Records or replaces a student's submission file.</summary>
    Task<Result<Guid>> SubmitAsync(
        Guid studentId,
        Guid assignmentId,
        Stream file,
        string originalFileName,
        CancellationToken cancellationToken = default);

    /// <summary>Opens a stored submission file after checking the caller may read it.</summary>
    Task<Result<SubmissionFileSnapshot>> GetSubmissionFileForStudentAsync(
        Guid studentId,
        Guid submissionId,
        CancellationToken cancellationToken = default);

    /// <summary>Opens an assignment attachment after checking the caller may read it.</summary>
    Task<Result<AssignmentFileSnapshot>> GetAttachmentForStudentAsync(
        Guid studentId,
        Guid assignmentId,
        CancellationToken cancellationToken = default);

    /// <summary>Offerings a teacher owns, for the assignment form's picker.</summary>
    Task<IReadOnlyList<AssignmentOfferingOption>> GetTeacherOfferingsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Writes an attachment to storage and returns its metadata. Exposed so the controller
    /// can upload without knowing the storage folder or the path-traversal rules.
    /// </summary>
    Task<StoredFile> StoreAttachmentAsync(
        Stream stream,
        string originalFileName,
        CancellationToken cancellationToken = default);

    /// <summary>Opens a stored file for streaming. The controller does no path work.</summary>
    Task<Stream?> OpenFileAsync(
        string storedFileName,
        CancellationToken cancellationToken = default);
}

public sealed class AssignmentService(
    IAssignmentRepository _repository,
    IFileStorage _storage,
    IDateTimeProvider _clock,
    ILogger<AssignmentService> _logger) : IAssignmentService
{
    /// <summary>Folder all assignment files live in, kept outside wwwroot.</summary>
    private const string Folder = "assignments";

    /// <summary>
    /// Local time, not UTC. A teacher types a deadline in their own timezone and a student
    /// compares it against their own wall clock, so evaluating against UTC would make the
    /// deadline appear to move by hours depending on where either party is.
    /// </summary>
    private DateTime Now => _clock.Now;

    public async Task<IReadOnlyList<AssignmentDto>> GetTeacherAssignmentsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default)
        => await _repository.GetTeacherAssignmentsAsync(teacherId, cancellationToken);

    public async Task<Result<AssignmentDto>> SaveAssignmentAsync(
        Guid teacherId,
        AssignmentFormDto form,
        StoredFile? attachment,
        CancellationToken cancellationToken = default)
    {
        // Ownership is verified server-side. Without this a teacher could set work on another
        // teacher's section simply by posting a different offering id.
        var owns = form.Id is null
            ? await _repository.IsTeacherOwnerOfOfferingAsync(teacherId, form.OfferingId, cancellationToken)
            : await _repository.IsTeacherOwnerAsync(teacherId, form.Id.Value, cancellationToken);

        if (!owns)
        {
            return Result<AssignmentDto>.Fail(
                Error.Forbidden("not_offering_teacher", "You are not the teacher for this course section."));
        }

        if (form.DueAt <= Now && form.Id is null)
        {
            return Result<AssignmentDto>.Fail(
                Error.Validation("deadline_in_past", "The due date must be in the future for a new assignment."));
        }

        var savedId = await _repository.SaveAssignmentAsync(
            new AssignmentWriteModel
            {
                Id = form.Id,
                OfferingId = form.OfferingId,
                Title = form.Title.Trim(),
                Description = string.IsNullOrWhiteSpace(form.Description) ? null : form.Description.Trim(),
                DueAt = form.DueAt,
                MaxMarks = form.MaxMarks,
                AllowsLateSubmission = form.AllowsLateSubmission,
                IsGraded = form.IsGraded,
                IsPublished = form.IsPublished,
                AttachmentStoredFileName = attachment?.StoredFileName,
                AttachmentOriginalFileName = attachment?.OriginalFileName
            },
            cancellationToken);

        _logger.LogInformation(
            "Assignment {Action} by teacher {TeacherId}: offering {OfferingId}, due {DueAt}, max {MaxMarks}.",
            form.Id is null ? "created" : "updated", teacherId, form.OfferingId, form.DueAt, form.MaxMarks);

        var saved = await _repository.GetAssignmentAsync(savedId, cancellationToken);

        return Result<AssignmentDto>.Success(saved ?? new AssignmentDto
        {
            Id = savedId,
            OfferingId = form.OfferingId,
            Title = form.Title,
            DueAt = form.DueAt,
            MaxMarks = form.MaxMarks
        });
    }

    public async Task<Result> DeleteAssignmentAsync(
        Guid teacherId,
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        if (!await _repository.IsTeacherOwnerAsync(teacherId, assignmentId, cancellationToken))
        {
            return Result.Failure(
                Error.Forbidden("not_assignment_owner", "You did not set this assignment."));
        }

        return await _repository.DeleteAssignmentAsync(assignmentId, cancellationToken)
            ? Result.Success()
            : Result.Failure(Error.NotFound("assignment_not_found", "That assignment was not found."));
}

    public async Task<Result<AssignmentGradingDto>> GetGradingAsync(
        Guid teacherId,
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        if (!await _repository.IsTeacherOwnerAsync(teacherId, assignmentId, cancellationToken))
        {
            return Result<AssignmentGradingDto>.Fail(
                Error.Forbidden("not_assignment_owner", "You did not set this assignment."));
        }

        var assignment = await _repository.GetAssignmentAsync(assignmentId, cancellationToken);

        if (assignment is null)
        {
            return Result<AssignmentGradingDto>.Fail(
                Error.NotFound("assignment_not_found", "That assignment was not found."));
        }

        var rows = await _repository.GetSubmissionsAsync(assignmentId, cancellationToken);

        // Averaged across graded rows only. Counting ungraded submissions as zero would drag
        // the average down for students a teacher simply has not got to yet.
        var graded = rows
            .Where(r => r.Status == SubmissionStatus.Graded && r.Percentage is not null)
            .Select(r => r.Percentage!.Value)
            .ToList();

        return Result<AssignmentGradingDto>.Success(new AssignmentGradingDto
        {
            Assignment = assignment,
            Rows = rows,
            AveragePercentage = graded.Count == 0
                ? null
                : Math.Round(graded.Average(), 2, MidpointRounding.AwayFromZero)
        });
    }

    public async Task<Result> GradeAsync(
        Guid teacherId,
        Guid submissionId,
        decimal marksAwarded,
        string? feedback,
        CancellationToken cancellationToken = default)
    {
        var assignmentId = await _repository.GetAssignmentIdForSubmissionAsync(
            submissionId, cancellationToken);

        if (assignmentId is null)
        {
            return Result.Failure(
                Error.NotFound("submission_not_found", "That submission was not found."));
        }

        if (!await _repository.IsTeacherOwnerAsync(teacherId, assignmentId.Value, cancellationToken))
        {
            _logger.LogWarning(
                "Teacher {TeacherId} tried to grade submission {SubmissionId} on an assignment they do not own.",
                teacherId, submissionId);

            return Result.Failure(
                Error.Forbidden("not_assignment_owner", "You did not set this assignment."));
        }

        var assignment = await _repository.GetAssignmentAsync(assignmentId.Value, cancellationToken);

        if (assignment is null)
        {
            return Result.Failure(
                Error.NotFound("assignment_not_found", "That assignment was not found."));
        }

        var current = await _repository.GetSubmissionStatusAsync(submissionId, cancellationToken);

        var decision = SubmissionPolicy.Evaluate(new GradingRequest(
            submissionId,
            marksAwarded,
            assignment.MaxMarks,
            assignment.IsGraded,
            current ?? SubmissionStatus.NotSubmitted));

        if (!decision.IsValid)
        {
            // Non-generic Result carries a single Error, so several violations are joined into
            // one message rather than silently dropped.
            return Result.Failure(Error.Rule(
                decision.Violations[0].Code,
                string.Join(" ", decision.Violations.Select(v => v.Message))));
        }

        var graded = await _repository.GradeSubmissionAsync(
            submissionId, marksAwarded, feedback, teacherId, cancellationToken);

        if (graded)
        {
            _logger.LogInformation(
                "Submission {SubmissionId} graded: {Marks}/{Max} by teacher {TeacherId}.",
                submissionId, marksAwarded, assignment.MaxMarks, teacherId);
        }

        return graded
            ? Result.Success()
            : Result.Failure(Error.NotFound("submission_not_found", "That submission was not found."));
    }

    public async Task<StudentAssignmentListDto> GetStudentAssignmentsAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        var assignments = await _repository.GetStudentAssignmentsAsync(studentId, cancellationToken);

        var graded = assignments
            .Where(a => a.Status == SubmissionStatus.Graded && a.Percentage is not null)
            .Select(a => a.Percentage!.Value)
            .ToList();

        return new StudentAssignmentListDto
        {
            Assignments = assignments,
            AveragePercentage = graded.Count == 0
                ? null
                : Math.Round(graded.Average(), 2, MidpointRounding.AwayFromZero)
        };
    }

    /// <summary>
    /// Records or replaces a student's submission file. The file is written first and the
    /// row updated after, because a rejected policy decision must not leave an orphaned file
    /// on disk that no database row references.
    /// </summary>
    public async Task<Result<Guid>> SubmitAsync(
        Guid studentId,
        Guid assignmentId,
        Stream file,
        string originalFileName,
        CancellationToken cancellationToken = default)
    {
        var assignment = await _repository.GetAssignmentAsync(assignmentId, cancellationToken);

        if (assignment is null || !assignment.IsPublished)
        {
            return Result<Guid>.Fail(
                Error.NotFound("assignment_not_found", "That assignment was not found."));
        }

        // Enrolment is re-checked here rather than trusted from the route, so a student
        // cannot submit work into a section they are not registered for.
        if (!await _repository.IsStudentEnrolledAsync(studentId, assignmentId, cancellationToken))
        {
            _logger.LogWarning(
                "Student {StudentId} tried to submit for assignment {AssignmentId} without an active registration.",
                studentId, assignmentId);

            return Result<Guid>.Fail(
                Error.Forbidden("not_registered", "You are not registered for this course section."));
        }

        var existing = await _repository.GetSubmissionForStudentAsync(
            studentId, assignmentId, cancellationToken);

        var decision = SubmissionPolicy.Evaluate(new SubmissionRequest(
            assignmentId,
            studentId,
            assignment.DueAt,
            Now,
            assignment.AllowsLateSubmission,
            assignment.IsGraded,
            existing?.Status ?? SubmissionStatus.NotSubmitted));

        if (!decision.CanSubmit)
        {
            return Result<Guid>.Fail(decision.Violations);
        }

        var stored = await _storage.SaveAsync(file, originalFileName, Folder, cancellationToken);

        var submissionId = await _repository.SaveSubmissionAsync(
            new SubmissionWriteModel
            {
                AssignmentId = assignmentId,
                StudentId = studentId,
                StoredFileName = stored.StoredFileName,
                OriginalFileName = stored.OriginalFileName,
                ContentType = stored.ContentType,
                SizeInBytes = stored.SizeInBytes,
                SubmittedAt = Now,
                Status = decision.Status
            },
            cancellationToken);

        _logger.LogInformation(
            "Submission recorded: student {StudentId}, assignment {AssignmentId}, status {Status}.",
            studentId, assignmentId, decision.Status);

        return Result<Guid>.Success(submissionId);
    }

    /// <summary>
    /// Authorizes a student reading their own submission. The file name is only returned
    /// after the ownership check, so a crafted id cannot be used to read another student's
    /// work by enumerating identifiers.
    /// </summary>
    public async Task<Result<SubmissionFileSnapshot>> GetSubmissionFileForStudentAsync(
        Guid studentId,
        Guid submissionId,
        CancellationToken cancellationToken = default)
    {
        var file = await _repository.GetSubmissionFileAsync(submissionId, cancellationToken);

        if (file is null)
        {
            return Result<SubmissionFileSnapshot>.Fail(
                Error.NotFound("submission_not_found", "That submission was not found."));
        }

        if (file.StudentId != studentId)
        {
            _logger.LogWarning(
                "Student {StudentId} tried to read submission {SubmissionId} belonging to another student.",
                studentId, submissionId);

            return Result<SubmissionFileSnapshot>.Fail(
                Error.Forbidden("not_submission_owner", "This submission belongs to another student."));
        }

        return Result<SubmissionFileSnapshot>.Success(file);
    }

    /// <summary>Authorizes a student reading an assignment attachment for a section they are in.</summary>
    public async Task<Result<AssignmentFileSnapshot>> GetAttachmentForStudentAsync(
        Guid studentId,
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        var attachment = await _repository.GetAssignmentAttachmentAsync(assignmentId, cancellationToken);

        if (attachment is null)
        {
            return Result<AssignmentFileSnapshot>.Fail(
                Error.NotFound("assignment_not_found", "That assignment was not found."));
        }

        if (!await _repository.IsStudentEnrolledAsync(studentId, assignmentId, cancellationToken))
        {
            return Result<AssignmentFileSnapshot>.Fail(
                Error.Forbidden("not_registered", "You are not registered for this course section."));
        }

        return Result<AssignmentFileSnapshot>.Success(attachment);
    }

    /// <summary>Opens a stored file for streaming. Exposed so the controller does no path work.</summary>
    public Task<Stream?> OpenFileAsync(
        string storedFileName,
        CancellationToken cancellationToken = default)
        => _storage.OpenReadAsync(storedFileName, Folder, cancellationToken);

    /// <summary>Offerings this teacher owns, resolved server-side for the form's picker.</summary>
    public Task<IReadOnlyList<AssignmentOfferingOption>> GetTeacherOfferingsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default)
        => _repository.GetTeacherOfferingsAsync(teacherId, cancellationToken);

    /// <summary>Stores an assignment attachment in the same folder as submissions.</summary>
    public Task<StoredFile> StoreAttachmentAsync(
        Stream stream,
        string originalFileName,
        CancellationToken cancellationToken = default)
        => _storage.SaveAsync(stream, originalFileName, Folder, cancellationToken);
}