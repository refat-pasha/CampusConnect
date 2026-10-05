namespace CampusConnect.Domain.Enums;

/// <summary>
/// What happened to an audited record. Stored as a short stable string so a report written
/// years from now still reads correctly even if the enum is reordered.
/// </summary>
public enum AuditAction
{
    /// <summary>A new record was created.</summary>
    Created = 1,

    /// <summary>An existing record was edited.</summary>
    Updated = 2,

    /// <summary>A record was soft-deleted.</summary>
    Deleted = 3,

    /// <summary>A record was hard-deleted. Rare; indicates a join or child row.</summary>
    HardDeleted = 4,

    /// <summary>A record was read in a way worth recording, e.g. a transcript export.</summary>
    Viewed = 5,

    /// <summary>A record was exported to CSV or PDF.</summary>
    Exported = 6,

    /// <summary>A login succeeded.</summary>
    Login = 7,

    /// <summary>A login failed.</summary>
    LoginFailed = 8
}