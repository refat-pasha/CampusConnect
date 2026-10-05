namespace CampusConnect.Domain.Common;

/// <summary>
/// Base type for business records that must never be physically removed, such as
/// students, registrations, results and fees.
/// </summary>
/// <remarks>
/// MUST implement <see cref="ISoftDeletable"/>. Both SoftDeleteInterceptor and the global
/// query filter in AppDbContext detect soft-deletable rows by that interface, so a missing
/// implementation silently degrades to a physical delete.
/// </remarks>
public abstract class SoftDeletableEntity : AuditableEntity, ISoftDeletable
{
    public bool IsDeleted { get; set; }

    public DateTime? DeletedAt { get; set; }

    public Guid? DeletedBy { get; set; }
}