namespace CampusConnect.Domain.Common;

/// <summary>
/// Base type for every persisted entity. Identifiers are assigned by the application
/// (Guid v7-style, time-ordered) so inserts do not fragment clustered indexes.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; protected set; } = NewId.Next();

    /// <summary>Row version used for optimistic concurrency on tables that need it.</summary>
    public byte[]? RowVersion { get; protected set; }
}