namespace CampusConnect.Domain.Common;

/// <summary>
/// Marks entities that must never be physically deleted, such as attendance records,
/// payments and audit logs. The marker documents intent; audit rows and payments are
/// excluded from soft delete by simply not implementing ISoftDeletable.
/// </summary>
public interface IImmutableHistory
{
}

/// <summary>Base entity for system-level reference and diagnostic records.</summary>
public abstract class SystemEntity : AuditableEntity
{
}