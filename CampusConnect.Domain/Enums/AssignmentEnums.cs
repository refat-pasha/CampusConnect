namespace CampusConnect.Domain.Enums;

/// <summary>Lifecycle of one student's submission for one assignment.</summary>
/// <remarks>
/// Status is derived, never set by the caller: <c>SubmissionPolicy</c> decides it from the
/// deadline and the current time. Keeping the decision in one pure place is what stops a late
/// submission from being recorded as an ordinary one.
/// </remarks>
public enum SubmissionStatus
{
    /// <summary>Nothing uploaded. The default for a student who has not started.</summary>
    NotSubmitted = 1,

    /// <summary>Uploaded on or before the deadline.</summary>
    Submitted = 2,

    /// <summary>Uploaded after the deadline. Requires the assignment to permit late work.</summary>
    Late = 3,

    /// <summary>Graded by a teacher. Terminal for the student.</summary>
    Graded = 4
}