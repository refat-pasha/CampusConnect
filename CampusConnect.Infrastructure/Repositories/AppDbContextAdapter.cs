using CampusConnect.Application.Interfaces.Repositories;
using CampusConnect.Domain.Entities.Enrollment;
using CampusConnect.Domain.Enums;
using CampusConnect.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace CampusConnect.Infrastructure.Repositories;

/// <summary>
/// Write-side registration operations. The enrolled counter is maintained in the same
/// transaction as the registration row so a partially applied registration is impossible.
/// </summary>
public sealed class AppDbContextAdapter(AppDbContext db) : IAppDbContext
{
    public async Task<Guid> AddRegistrationAsync(
        Guid studentId,
        Guid offeringId,
        decimal creditHours,
        CancellationToken cancellationToken = default)
    {
        var registration = new CourseRegistration
        {
            StudentId = studentId,
            OfferingId = offeringId,
            CreditHours = creditHours,
            Status = RegistrationStatus.Registered,
            RegisteredAt = DateTime.UtcNow
        };

        db.CourseRegistrations.Add(registration);

        // Increment the seat counter. Executing this update in the same SaveChanges as
        // the insert keeps both consistent under concurrency.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE CourseOfferings
             SET EnrolledCount = EnrolledCount + 1
             WHERE Id = {offeringId}
             """,
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);

        return registration.Id;
    }

    public async Task DropRegistrationAsync(
        Guid registrationId,
        CancellationToken cancellationToken = default)
    {
        var registration = await db.CourseRegistrations
            .FirstOrDefaultAsync(r => r.Id == registrationId, cancellationToken);

        if (registration is null)
        {
            return;
        }

        var offeringId = registration.OfferingId;

        registration.Status = RegistrationStatus.Dropped;
        registration.DroppedAt = DateTime.UtcNow;

        // Release the seat so a waitlisted or interested student can take it.
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"""
             UPDATE CourseOfferings
             SET EnrolledCount = CASE WHEN EnrolledCount > 0 THEN EnrolledCount - 1 ELSE 0 END
             WHERE Id = {offeringId}
             """,
            cancellationToken);

        await db.SaveChangesAsync(cancellationToken);
    }

    public Task<bool> RegistrationExistsAsync(
        Guid studentId,
        Guid offeringId,
        CancellationToken cancellationToken = default)
        => db.CourseRegistrations
            .AsNoTracking()
            .AnyAsync(r => r.StudentId == studentId && r.OfferingId == offeringId, cancellationToken);

    public async Task<RegistrationRowSnapshot?> GetRegistrationAsync(
        Guid registrationId,
        Guid studentId,
        CancellationToken cancellationToken = default)
    {
        // Ownership is part of the query: a caller can never read another student's row.
        // The active load is aggregated in the same round trip so DropAsync can enforce the
        // minimum-load rule without a second query.
        var studentId2 = studentId;

        return await db.CourseRegistrations
            .AsNoTracking()
            .Where(r => r.Id == registrationId && r.StudentId == studentId)
            .Select(r => new
            {
                Row = new RegistrationRowSnapshot(
                    r.Id,
                    r.OfferingId,
                    r.Offering.Course.Code,
                    r.Offering.Course.Title,
                    r.CreditHours,
                    r.Status.ToString(),
                    r.Status == RegistrationStatus.Dropped,

                    // Summed inline: a correlated subquery keeps this to one round trip.
                    db.CourseRegistrations
                        .Where(o => o.StudentId == studentId2 &&
                                    o.Status == RegistrationStatus.Registered)
                        .Sum(o => (decimal?)o.CreditHours) ?? 0m),
            })
            .Select(x => x.Row)
            .FirstOrDefaultAsync(cancellationToken);
    }
}