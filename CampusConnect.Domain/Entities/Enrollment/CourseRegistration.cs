using CampusConnect.Domain.Common;
using CampusConnect.Domain.Enums;

namespace CampusConnect.Domain.Entities.Enrollment;

/// <summary>
/// A student's enrollment in one course offering. This is the record the registration
/// engine creates and the whole academic history hangs from.
/// </summary>
/// <remarks>
/// Soft deletable so an accidental drop never destroys a registration; the Phase 4
/// engine only ever changes Status, and a true drop requires the add/drop window.
/// </remarks>
public class CourseRegistration : SoftDeletableEntity
{
    public Guid StudentId { get; set; }

    public Guid OfferingId { get; set; }

    public RegistrationStatus Status { get; set; } = RegistrationStatus.Registered;

    public DateTime RegisteredAt { get; set; }

    public DateTime? DroppedAt { get; set; }

    /// <summary>Credits at the moment of registration, snapshotted for audit purposes.</summary>
    public decimal CreditHours { get; set; }

    /// <summary>Position in the waitlist, null unless the status is Waitlisted.</summary>
    public int? WaitlistPosition { get; set; }

    // Navigation
    public People.Student Student { get; set; } = null!;

    public Academics.CourseOffering Offering { get; set; } = null!;

    /// <summary>
    /// A registration counts toward the credit load only while the student is actually
    /// enrolled. Dropped and waitlisted rows must not inflate a credit total.
    /// </summary>
    public bool CountsTowardsCredits => Status == RegistrationStatus.Registered;
}