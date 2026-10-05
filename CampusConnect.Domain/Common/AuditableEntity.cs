namespace CampusConnect.Domain.Common;

/// <summary>
/// Adds creation and modification tracking. Values are stamped automatically by
/// AuditSaveChangesInterceptor, so services never set them by hand.
/// </summary>
public abstract class AuditableEntity : BaseEntity
{
    public DateTime CreatedAt { get; set; }

    public Guid? CreatedBy { get; set; }

    public DateTime? UpdatedAt { get; set; }

    public Guid? UpdatedBy { get; set; }
}