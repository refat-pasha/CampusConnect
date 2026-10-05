namespace CampusConnect.Domain.Enums;

/// <summary>How an exam or sitting is classified.</summary>
public enum ExamType
{
    Midterm = 1,
    Final = 2,
    Quiz = 3,
    Practical = 4,
    Project = 5,
    Makeup = 6
}

/// <summary>Lifecycle of a scheduled exam.</summary>
public enum ExamStatus
{
    /// <summary>Dates and rooms decided; not yet visible to students.</summary>
    Draft = 1,

    /// <summary>Published to students; they can see the date, time and room.</summary>
    Published = 2,

    /// <summary>The exam has been sat; marks are being entered.</summary>
    Conducted = 3,

    /// <summary>Marks are final and published to students.</summary>
    ResultsPublished = 4,

    Cancelled = 5
}

/// <summary>
/// Whether a published result counts toward a student's CGPA.
/// </summary>
public enum ResultStatus
{
    /// <summary>Marks entered by a teacher but not yet published by the registrar.</summary>
    Pending = 1,

    /// <summary>Published and visible to the student. Counts toward CGPA.</summary>
    Published = 2,

    /// <summary>Published, but failed. Counts as an attempt with no earned credits.</summary>
    Failed = 3
}