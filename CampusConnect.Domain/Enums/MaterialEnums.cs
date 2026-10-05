namespace CampusConnect.Domain.Enums;

/// <summary>What kind of study material a record is.</summary>
public enum MaterialType
{
    /// <summary>Lecture slides or notes.</summary>
    LectureNotes = 1,

    /// <summary>Past paper or sample question set.</summary>
    PastPaper = 2,

    /// <summary>Textbook, reader or handbook.</summary>
    Textbook = 3,

    /// <summary>Supplementary reading.</summary>
    Reading = 4,

    /// <summary>Recorded material or its transcript.</summary>
    Recording = 5,

    /// <summary>Anything that does not fit the categories above.</summary>
    Other = 6
}

/// <summary>Who may see a piece of study material.</summary>
public enum MaterialVisibility
{
    /// <summary>Any signed-in user of the university.</summary>
    Everyone = 1,

    /// <summary>Students only.</summary>
    Students = 2,

    /// <summary>Teachers only.</summary>
    Teachers = 3,

    /// <summary>Only students registered for the offering, and its teacher.</summary>
    /// <remarks>
    /// The strictest option, and the one worth defaulting to: course material is often
    /// prepared by a teacher who also teaches it, and "everyone" would leak next year's
    /// material to students who cannot sit the course.
    /// </remarks>
    EnrolledOnly = 4
}

/// <summary>Lifecycle of a material record.</summary>
public enum MaterialStatus
{
    /// <summary>Visible to its audience.</summary>
    Published = 1,

    /// <summary>Withdrawn by the teacher; hidden but kept for the record.</summary>
    Archived = 2
}