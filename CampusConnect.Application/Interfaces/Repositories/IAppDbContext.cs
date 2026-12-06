namespace CampusConnect.Application.Interfaces.Repositories;

/// <summary>
/// Write-side operations the registration service needs. Kept separate from
/// IGenericRepository because these mutate counters that must stay consistent with the
/// registration rows, which a generic repository cannot express.
/// </summary>
public interface IAppDbContext
{
    /// <summary>Adds a registration and increments the offering's enrolled count atomically.</summary>
    Task<Guid> AddRegistrationAsync(
        Guid studentId,
        Guid offeringId,
        decimal creditHours,
        CancellationToken cancellationToken = default);

    /// <summary>Marks a registration dropped and releases its seat.</summary>
    Task DropRegistrationAsync(
        Guid registrationId,
        CancellationToken cancellationToken = default);

    /// <summary>True when the student already has a row for this offering.</summary>
    Task<bool> RegistrationExistsAsync(
        Guid studentId,
        Guid offeringId,
        CancellationToken cancellationToken = default);

    /// <summary>Loads a registration the student owns, or null.</summary>
    Task<RegistrationRowSnapshot?> GetRegistrationAsync(
        Guid registrationId,
        Guid studentId,
        CancellationToken cancellationToken = default);
}

public sealed record RegistrationRowSnapshot(
    Guid Id,
    Guid OfferingId,
    string CourseCode,
    string Title,
    decimal CreditHours,
    string Status,
    bool IsDropped,

    /// <summary>
    /// The student's total active load this semester. Carried on the row so <c>DropAsync</c>
    /// can apply the minimum-load rule from one query, instead of reloading every
    /// registration just to sum the credits.
    /// </summary>
    decimal CurrentRegisteredCredits);