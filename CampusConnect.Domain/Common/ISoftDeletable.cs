namespace CampusConnect.Domain.Common;

/// <summary>
/// Marks entities that support soft deletion. Kept separate from SoftDeletableEntity so
/// the DbContext can apply query filters generically without relying on inheritance.
/// </summary>
public interface ISoftDeletable
{
    bool IsDeleted { get; set; }

    DateTime? DeletedAt { get; set; }

    Guid? DeletedBy { get; set; }
}