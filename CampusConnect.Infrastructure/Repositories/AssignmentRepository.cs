namespace CampusConnect.Infrastructure.Repositories;

using CampusConnect.Application.DTOs.Assignments;
using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Entities.Teaching;
using CampusConnect.Domain.Enums;
using CampusConnect.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

/// <summary>Assignment and submission queries resolved as SQL projections.</summary>
public sealed class AssignmentRepository(AppDbContext db) : IAssignmentRepository
{
    public async Task<IReadOnlyList<AssignmentDto>> GetTeacherAssignmentsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default)
    {
        return await db.Assignments
            .AsNoTracking()
            .Where(a => a.Offering.TeacherId == teacherId)
            .OrderBy(a => a.DueAt)
            .Select(a => new AssignmentDto
            {
                Id = a.Id,
                OfferingId = a.OfferingId,
                CourseCode = a.Offering.Course.Code,
                CourseTitle = a.Offering.Course.Title,
                SectionCode = a.Offering.SectionCode,
                Title = a.Title,
                Description = a.Description,
                DueAt = a.DueAt,
                MaxMarks = a.MaxMarks,
                AllowsLateSubmission = a.AllowsLateSubmission,
                IsGraded = a.IsGraded,
                IsPublished = a.IsPublished,
                AttachmentOriginalFileName = a.AttachmentOriginalFileName,
                HasAttachment = a.AttachmentStoredFileName != null,
                SubmittedCount = a.Submissions.Count,
                ExpectedCount = db.CourseRegistrations.Count(r =>
                    r.OfferingId == a.OfferingId &&
                    r.Status == RegistrationStatus.Registered)
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<AssignmentDto?> GetAssignmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        return await db.Assignments
            .AsNoTracking()
            .Where(a => a.Id == assignmentId)
            .Select(a => new AssignmentDto
            {
                Id = a.Id,
                OfferingId = a.OfferingId,
                CourseCode = a.Offering.Course.Code,
                CourseTitle = a.Offering.Course.Title,
                SectionCode = a.Offering.SectionCode,
                Title = a.Title,
                Description = a.Description,
                DueAt = a.DueAt,
                MaxMarks = a.MaxMarks,
                AllowsLateSubmission = a.AllowsLateSubmission,
                IsGraded = a.IsGraded,
                IsPublished = a.IsPublished,
                AttachmentOriginalFileName = a.AttachmentOriginalFileName,
                HasAttachment = a.AttachmentStoredFileName != null,
                SubmittedCount = a.Submissions.Count,
                ExpectedCount = db.CourseRegistrations.Count(r =>
                    r.OfferingId == a.OfferingId &&
                    r.Status == RegistrationStatus.Registered)
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<Guid> SaveAssignmentAsync(
        AssignmentWriteModel model,
        CancellationToken cancellationToken = default)
    {
        Assignment assignment;

        if (model.Id is { } existingId)
        {
            assignment = await db.Assignments
                .FirstOrDefaultAsync(a => a.Id == existingId, cancellationToken)
                ?? throw new InvalidOperationException($"Assignment {existingId} no longer exists.");
        }
        else
        {
            assignment = new Assignment { OfferingId = model.OfferingId };
            db.Assignments.Add(assignment);
        }

        assignment.Title = model.Title;
        assignment.Description = model.Description;
        assignment.DueAt = model.DueAt;
        assignment.MaxMarks = model.MaxMarks;
        assignment.AllowsLateSubmission = model.AllowsLateSubmission;
        assignment.IsGraded = model.IsGraded;

        // A newly published assignment gets a publication stamp. An existing one keeps its
        // original date, so "published on" stays a historical fact rather than moving each
        // time a teacher edits the title.
        if (model.IsPublished)
        {
            assignment.IsPublished = true;
            assignment.PublishedAt ??= DateTime.UtcNow;
        }
        else
        {
            assignment.IsPublished = false;
        }

        // Only overwritten when a new file was supplied, so an edit without a re-upload keeps
        // the attachment it already had.
        if (model.AttachmentStoredFileName is not null)
        {
            assignment.AttachmentStoredFileName = model.AttachmentStoredFileName;
            assignment.AttachmentOriginalFileName = model.AttachmentOriginalFileName;
        }

        await db.SaveChangesAsync(cancellationToken);

        return assignment.Id;
    }

    public async Task<bool> DeleteAssignmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        var assignment = await db.Assignments
            .FirstOrDefaultAsync(a => a.Id == assignmentId, cancellationToken);

        if (assignment is null)
        {
            return false;
        }

        // The soft-delete interceptor converts this Remove into an IsDeleted flag.
        db.Assignments.Remove(assignment);
        await db.SaveChangesAsync(cancellationToken);

        return true;
    }

    /// <summary>
    /// Registers or replaces one student's submission. Re-submitting updates the existing
    /// row rather than inserting, so a student correcting a file cannot accumulate versions
    /// or violate the (assignment, student) unique index.
    /// </summary>
    public async Task<Guid> SaveSubmissionAsync(
        SubmissionWriteModel model,
        CancellationToken cancellationToken = default)
    {
        var existing = await db.AssignmentSubmissions
            .FirstOrDefaultAsync(s =>
                s.AssignmentId == model.AssignmentId &&
                s.StudentId == model.StudentId,
                cancellationToken);

        AssignmentSubmission submission;

        if (existing is null)
        {
            submission = new AssignmentSubmission
            {
                AssignmentId = model.AssignmentId,
                StudentId = model.StudentId
            };

            db.AssignmentSubmissions.Add(submission);
        }
        else
        {
            submission = existing;

            // Re-submitting must clear any marks already awarded: the file the teacher read is
            // no longer the file being assessed, so keeping the old mark would be a lie.
            submission.MarksAwarded = null;
            submission.Feedback = null;
            submission.GradedAt = null;
            submission.GradedBy = null;
        }

        submission.StoredFileName = model.StoredFileName;
        submission.OriginalFileName = model.OriginalFileName;
        submission.ContentType = model.ContentType;
        submission.SizeInBytes = model.SizeInBytes;
        submission.SubmittedAt = model.SubmittedAt;
        submission.Status = model.Status;

        await db.SaveChangesAsync(cancellationToken);

        return submission.Id;
    }

    /// <summary>
    /// Grading rows. Registered students with no submission appear as NotSubmitted so a
    /// teacher sees the whole cohort, not only the hands that turned work in.
    /// </summary>
    public async Task<IReadOnlyList<SubmissionRowDto>> GetSubmissionsAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        var assignment = await db.Assignments
            .AsNoTracking()
            .Where(a => a.Id == assignmentId)
            .Select(a => new { a.Id, a.OfferingId, a.MaxMarks })
            .FirstOrDefaultAsync(cancellationToken);

        if (assignment is null)
        {
            return [];
        }

        var rows = await db.AssignmentSubmissions
            .AsNoTracking()
            .Where(s => s.AssignmentId == assignmentId)
            .OrderBy(s => s.Student.StudentNumber)
            .Select(s => new SubmissionRowDto
            {
                SubmissionId = s.Id,
                StudentId = s.StudentId,
                StudentNumber = s.Student.StudentNumber,
                StudentName = s.Student.FirstName + " " + s.Student.LastName,
                Status = s.Status,
                SubmittedAt = s.SubmittedAt,
                OriginalFileName = s.OriginalFileName,
                MarksAwarded = s.MarksAwarded,
                Percentage = s.MarksAwarded == null || assignment.MaxMarks <= 0m
                    ? null
                    : Math.Round(s.MarksAwarded.Value * 100m / assignment.MaxMarks, 2),
                Feedback = s.Feedback
            })
            .ToListAsync(cancellationToken);

        var registered = await db.CourseRegistrations
            .AsNoTracking()
            .Where(r => r.OfferingId == assignment.OfferingId &&
                        r.Status == RegistrationStatus.Registered)
            .OrderBy(r => r.Student.StudentNumber)
            .Select(r => new SubmissionRowDto
            {
                StudentId = r.StudentId,
                StudentNumber = r.Student.StudentNumber,
                StudentName = r.Student.FirstName + " " + r.Student.LastName,
                Status = SubmissionStatus.NotSubmitted,
                OriginalFileName = string.Empty
            })
            .ToListAsync(cancellationToken);

        // Registered students who never submitted are appended; anyone who did submit is
        // already represented by the first query.
        var submittedIds = rows.Select(r => r.StudentId).ToHashSet();

        rows.AddRange(registered.Where(r => !submittedIds.Contains(r.StudentId)));

        return rows.OrderBy(r => r.StudentNumber).ToList();
    }

    public async Task<bool> GradeSubmissionAsync(
        Guid submissionId,
        decimal marksAwarded,
        string? feedback,
        Guid graderId,
        CancellationToken cancellationToken = default)
    {
        var submission = await db.AssignmentSubmissions
            .FirstOrDefaultAsync(s => s.Id == submissionId, cancellationToken);

        if (submission is null)
        {
            return false;
        }

        submission.MarksAwarded = marksAwarded;
        submission.Feedback = string.IsNullOrWhiteSpace(feedback) ? null : feedback.Trim();
        submission.GradedAt = DateTime.UtcNow;
        submission.GradedBy = graderId;

        // Grading is terminal for the student, and it also stops a further re-submission from
        // silently wiping the mark that was just awarded.
        submission.Status = SubmissionStatus.Graded;

        await db.SaveChangesAsync(cancellationToken);

        return true;
    }

    public async Task<IReadOnlyList<StudentAssignmentDto>> GetStudentAssignmentsAsync(
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        // The projection carries the assignment and the optional submission side by side, so the
        // final DTO is assembled once in memory rather than duplicated inside the SQL shape.
        var rows = await db.Assignments
            .AsNoTracking()
            .Where(a => a.IsPublished &&
                        db.CourseRegistrations.Any(r =>
                            r.StudentId == studentId &&
                            r.OfferingId == a.OfferingId &&
                            r.Status == RegistrationStatus.Registered))
            .OrderBy(a => a.DueAt)
            .Select(a => new
            {
                Assignment = new StudentAssignmentDto
                {
                    AssignmentId = a.Id,
                    Title = a.Title,
                    Description = a.Description,
                    CourseCode = a.Offering.Course.Code,
                    SectionCode = a.Offering.SectionCode,
                    DueAt = a.DueAt,
                    MaxMarks = a.MaxMarks,
                    AllowsLateSubmission = a.AllowsLateSubmission,
                    IsGraded = a.IsGraded,
                    HasAttachment = a.AttachmentStoredFileName != null,
                    AttachmentOriginalFileName = a.AttachmentOriginalFileName
                },
                Submission = db.AssignmentSubmissions
                    .Where(s => s.AssignmentId == a.Id && s.StudentId == studentId)
                    .Select(s => new
                    {
                        s.Id,
                        s.Status,
                        s.SubmittedAt,
                        s.OriginalFileName,
                        s.MarksAwarded,
                        s.Feedback
                    })
                    .FirstOrDefault()
            })
            .ToListAsync(cancellationToken);

        return rows.Select(x => new StudentAssignmentDto
            {
                AssignmentId = x.Assignment.AssignmentId,
                Title = x.Assignment.Title,
                Description = x.Assignment.Description,
                CourseCode = x.Assignment.CourseCode,
                SectionCode = x.Assignment.SectionCode,
                DueAt = x.Assignment.DueAt,
                MaxMarks = x.Assignment.MaxMarks,
                AllowsLateSubmission = x.Assignment.AllowsLateSubmission,
                IsGraded = x.Assignment.IsGraded,
                HasAttachment = x.Assignment.HasAttachment,
                AttachmentOriginalFileName = x.Assignment.AttachmentOriginalFileName,
                Status = x.Submission?.Status ?? SubmissionStatus.NotSubmitted,
                SubmittedAt = x.Submission?.SubmittedAt,
                SubmittedFileName = x.Submission?.OriginalFileName,
                MarksAwarded = x.Submission?.MarksAwarded,
                Percentage = x.Submission?.MarksAwarded is { } marks && x.Assignment.MaxMarks > 0m
                    ? Math.Round(marks * 100m / x.Assignment.MaxMarks, 2)
                    : null,
                Feedback = x.Submission?.Feedback
            })
            .ToList();
    }

    public async Task<SubmissionFileSnapshot?> GetSubmissionFileAsync(
        Guid submissionId,
        CancellationToken cancellationToken = default)
    {
        return await db.AssignmentSubmissions
            .AsNoTracking()
            .Where(s => s.Id == submissionId)
            .Select(s => new SubmissionFileSnapshot(
                s.Id,
                s.StudentId,
                s.AssignmentId,
                s.StoredFileName,
                s.OriginalFileName,
                s.ContentType))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AssignmentFileSnapshot?> GetAssignmentAttachmentAsync(
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        return await db.Assignments
            .AsNoTracking()
            .Where(a => a.Id == assignmentId)
            .Select(a => new AssignmentFileSnapshot(
                a.Id,
                a.OfferingId,
                a.AttachmentStoredFileName,
                a.AttachmentOriginalFileName,
                a.AttachmentStoredFileName != null ? "application/octet-stream" : string.Empty))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<bool> IsStudentEnrolledAsync(
        Guid studentId,
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        return await db.Assignments
            .AsNoTracking()
            .Where(a => a.Id == assignmentId)
            .AnyAsync(a => db.CourseRegistrations.Any(r =>
                r.StudentId == studentId &&
                r.OfferingId == a.OfferingId &&
                r.Status == RegistrationStatus.Registered),
                cancellationToken);
    }

    public async Task<bool> IsTeacherOwnerAsync(
        Guid teacherId,
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        return await db.Assignments
            .AsNoTracking()
            .AnyAsync(a => a.Id == assignmentId && a.Offering.TeacherId == teacherId, cancellationToken);
    }

    public Task<bool> IsTeacherOwnerOfOfferingAsync(
        Guid teacherId,
        Guid offeringId,
        CancellationToken cancellationToken = default)
        => db.CourseOfferings
            .AsNoTracking()
            .AnyAsync(o => o.Id == offeringId && o.TeacherId == teacherId, cancellationToken);

    public async Task<Guid?> GetAssignmentIdForSubmissionAsync(
        Guid submissionId,
        CancellationToken cancellationToken = default)
    {
        return await db.AssignmentSubmissions
            .AsNoTracking()
            .Where(s => s.Id == submissionId)
            .Select(s => (Guid?)s.AssignmentId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<SubmissionStatus?> GetSubmissionStatusAsync(
        Guid submissionId,
        CancellationToken cancellationToken = default)
    {
        return await db.AssignmentSubmissions
            .AsNoTracking()
            .Where(s => s.Id == submissionId)
            .Select(s => (SubmissionStatus?)s.Status)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AssignmentOfferingOption>> GetTeacherOfferingsAsync(
        Guid teacherId,
        CancellationToken cancellationToken = default)
    {
        return await db.CourseOfferings
            .AsNoTracking()
            .Where(o => o.TeacherId == teacherId && o.IsActive)
            .OrderBy(o => o.Course.Code)
            .Select(o => new AssignmentOfferingOption(
                o.Id,
                o.Course.Code,
                o.Course.Title,
                o.SectionCode,
                o.EnrolledCount))
            .ToListAsync(cancellationToken);
    }

    public async Task<SubmissionSnapshot?> GetSubmissionForStudentAsync(
        Guid studentId,
        Guid assignmentId,
        CancellationToken cancellationToken = default)
    {
        return await db.AssignmentSubmissions
            .AsNoTracking()
            .Where(s => s.AssignmentId == assignmentId && s.StudentId == studentId)
            .Select(s => new SubmissionSnapshot(s.Id, s.Status, s.StoredFileName))
            .FirstOrDefaultAsync(cancellationToken);
    }
}