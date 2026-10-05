using CampusConnect.Domain.Common;

namespace CampusConnect.Domain.Exceptions;

/// <summary>
/// Raised when the request collides with existing data, such as a duplicate unique key
/// or a schedule conflict. Maps to HTTP 409.
/// </summary>
public class ConflictException : Exception
{
    public ConflictException(string message, string code = "conflict") : base(message)
        => Error = Error.Conflict(code, message);

    public Error Error { get; }
}