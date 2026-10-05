namespace CampusConnect.Domain.Common;

/// <summary>
/// Abstraction over the system clock. Declared in Domain so any layer can depend on it
/// without an outward reference, and so time-dependent business rules stay unit-testable:
/// tests inject a fake clock instead of manipulating system time.
/// </summary>
public interface IDateTimeProvider
{
    DateTime UtcNow { get; }

    DateTime Now => UtcNow.ToLocalTime();

    DateOnly Today => DateOnly.FromDateTime(Now);
}

/// <summary>Default clock backed by the system time.</summary>
public sealed class SystemClock : IDateTimeProvider
{
    public static SystemClock Instance { get; } = new();

    public DateTime UtcNow => DateTime.UtcNow;
}