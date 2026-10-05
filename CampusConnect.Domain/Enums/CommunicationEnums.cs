namespace CampusConnect.Domain.Enums;

/// <summary>Who a broadcast notice is addressed to.</summary>
public enum NoticeAudience
{
    /// <summary>Every signed-in user.</summary>
    Everyone = 1,

    Students = 2,
    Teachers = 3,
    /// <summary>Administrative staff: admin, registrar, department admin, finance.</summary>
    Staff = 4,

    /// <summary>Audience chosen by role name rather than one of the groups above.</summary>
    SpecificRole = 5
}

/// <summary>How prominent a notice is in the feed.</summary>
public enum NoticeSeverity
{
    Information = 1,
    Warning = 2,
    Critical = 3
}

/// <summary>What produced a notification, so the UI can pick an icon and a link target.</summary>
public enum NotificationKind
{
    General = 1,

    /// <summary>A registrar published results.</summary>
    ResultPublished = 2,

    /// <summary>An assignment was posted or a submission was graded.</summary>
    Assignment = 3,

    /// <summary>An exam was scheduled or rescheduled.</summary>
    Exam = 4,

    /// <summary>A fee payment was recorded, reversed, or a scholarship awarded.</summary>
    Fee = 5,

    /// <summary>A notice was broadcast.</summary>
    Notice = 6
}