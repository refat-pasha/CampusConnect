namespace CampusConnect.Domain.Enums;

/// <summary>
/// Academic standing. Probation restricts credit load; suspension and withdrawal block
/// registration entirely. The rule engine in Phase 4 reads this value.
/// </summary>
public enum StudentStatus
{
    Active = 1,
    OnProbation = 2,
    Suspended = 3,
    OnLeave = 4,
    Graduated = 5,
    Withdrawn = 6
}

public enum TeacherStatus
{
    Active = 1,
    OnLeave = 2,
    Retired = 3
}