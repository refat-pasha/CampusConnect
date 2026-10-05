using CampusConnect.Domain.Common;

namespace CampusConnect.Domain.Exceptions;

/// <summary>
/// Raised when an entity cannot be found, or when it exists but is outside the caller's
/// scope. Both map to 404 so the API never confirms the existence of records the
/// caller is not allowed to see.
/// </summary>
public class EntityNotFoundException : Exception
{
    public EntityNotFoundException(string entityName, object key)
        : base($"{entityName} '{key}' was not found.")
        => Error = Error.NotFound("not_found", $"{entityName} was not found.");

    public EntityNotFoundException(string message, Error error) : base(message)
        => Error = error;

    public Error Error { get; }
}