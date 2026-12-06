using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

namespace CampusConnect.Domain.Entities.Academics;

/// <summary>
/// An academic term with its full calendar. Dates drive registration eligibility and
/// add/drop windows, so they are stored as data rather than hardcoded anywhere.
/// </summary>
public class Semester : SoftDeletableEntity
{
    /// <summary>Display name, e.g. "Fall 2026".</summary>
    public string Name { get; set; } = null!;

    /// <summary>Unique code, e.g. "FALL-2026".</summary>
    public string Code { get; set; } = null!;

    /// <summary>Calendar year this term belongs to.</summary>
    public int AcademicYear { get; set; }

    public Term Term { get; set; }

    public DateOnly StartDate { get; set; }

    public DateOnly EndDate { get; set; }

    public DateOnly RegistrationStart { get; set; }

    public DateOnly RegistrationEnd { get; set; }

    public DateOnly DropStart { get; set; }

    public DateOnly DropEnd { get; set; }

    public DateOnly ExamStart { get; set; }

    public DateOnly ExamEnd { get; set; }

    /// <summary>Emergency override that opens registration regardless of the date window.</summary>
    public bool IsRegistrationOpen { get; set; }

    /// <summary>Exactly one semester is current; the service layer enforces that.</summary>
    public bool IsCurrent { get; set; }

    public bool IsActive { get; set; } = true;

    // Navigation
    public ICollection<CourseOffering> Offerings { get; set; } = new List<CourseOffering>();

    /// <summary>True when the registration window is open on the supplied date.</summary>
    /// <remarks>
    /// Pure and date-driven so it can be unit-tested with an injected clock instead of
    /// by manipulating system time.
    /// </remarks>
    public bool IsRegistrationOpenOn(DateOnly today)
        => IsRegistrationOpen || (today >= RegistrationStart && today <= RegistrationEnd);

    /// <summary>True when the add/drop window is open on the supplied date.</summary>
    public bool IsDropWindowOpenOn(DateOnly today)
        => today >= DropStart && today <= DropEnd;
}