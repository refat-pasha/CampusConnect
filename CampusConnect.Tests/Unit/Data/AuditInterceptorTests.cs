namespace CampusConnect.Tests.Unit.Data;

using CampusConnect.Application.Interfaces;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Domain.Entities.Identity;
using CampusConnect.Domain.Entities.System;
using CampusConnect.Domain.Enums;
using CampusConnect.Infrastructure.Data.Interceptors;
using CampusConnect.Infrastructure.Data;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Xunit;

/// <summary>Ambient identity supplied by the test.</summary>
internal sealed class StubCurrentUser(Guid? userId = null) : ICurrentUser
{
    public Guid? UserId { get; } = userId;

    public string? UserName => "tester@campus.edu";

    public string? Email => UserName;

    public bool IsAuthenticated => true;

    public IReadOnlyCollection<string> Roles { get; } = [];

    public Guid? StudentId { get; init; }

    public Guid? TeacherId { get; init; }

    public Guid? DepartmentId { get; init; }

    public bool IsInRole(string role) => false;

    public Guid GetRequiredUserId() => UserId ?? throw new InvalidOperationException("No user id.");
}

/// <summary>Ambient request details supplied by the test.</summary>
internal sealed class StubRequestContext(string? correlationId = null, string? ip = null)
    : IRequestContext
{
    public string? IpAddress { get; } = ip ?? "203.0.113.9";

    public string? CorrelationId { get; } = correlationId ?? "test-correlation-id";

    public bool IsAvailable => true;
}

/// <summary>A clock the test controls, so timestamps are assertable.</summary>
internal sealed class FixedClock(DateTime utcNow) : IDateTimeProvider
{
    public DateTime UtcNow { get; } = utcNow;
}
/// <summary>
/// The audit interceptor.
/// <para>
/// These are the load-bearing cases. Each one is a way the audit trail could keep "working" â€”
/// returning rows, no errors â€” while being worthless: recording the wrong actor, losing the
/// correlation id, filing a soft delete as an ordinary update, or recording itself.
/// </para>
/// </summary>
public class AuditInterceptorTests
{
    private static readonly DateTime Now = new(2026, 5, 1, 12, 0, 0, DateTimeKind.Utc);

    private static readonly Guid ActorId = Guid.Parse("aaaaaaaa-0000-0000-0000-000000000001");

    private static AppDbContext Build(
        ICurrentUser? user = null,
        IRequestContext? request = null)
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"audit-{Guid.NewGuid()}")

            // Registered through the options builder, which is where DbContextOptions
            // interceptors live. AddDataInterceptors does the same thing at DI level; here the
            // test wires one interceptor directly so it is exercised in isolation.
            .AddInterceptors(
                new AuditSaveChangesInterceptor(
                    user ?? new StubCurrentUser(ActorId),
                    request ?? new StubRequestContext(),
                    new FixedClock(Now)),

                // SoftDeleteInterceptor is registered alongside it, exactly as
                // AddDataInterceptors does in production. Without it a Remove() is a genuine hard
                // delete, so the audit row would correctly say HardDeleted and this test would be
                // asserting the wrong thing about the application rather than about the interceptor.
                new SoftDeleteInterceptor(
                    user ?? new StubCurrentUser(ActorId),
                    new FixedClock(Now)))
            .Options;

        var context = new AppDbContext(options);

        return context;
    }

    private static Department NewDepartment(string code = "CS") => new()
    {
        Code = code,
        Name = "Computer Science",
        IsActive = true
    };

    [Fact]
    public async Task CreatingARecord_ShouldWriteAnAuditRow()
    {
        var db = Build();

        db.Departments.Add(NewDepartment());
        await db.SaveChangesAsync();

        var audit = await db.AuditLogs.SingleAsync();

        audit.Action.Should().Be(AuditAction.Created);
        audit.EntityName.Should().Be(nameof(Department));

        // The whole point of the trail: who did it, and when.
        audit.ActorId.Should().Be(ActorId);
        audit.ActorName.Should().Be("tester@campus.edu");
        audit.OccurredAt.Should().Be(Now);
        audit.EntityId.Should().NotBe(Guid.Empty);
    }

    [Fact]
    public async Task AnAuditRow_ShouldCarryTheCorrelationIdAndIp()
    {
        // These two columns are what let a user-reported failure be traced to the exact request.
        var db = Build(
            new StubCurrentUser(ActorId),
            new StubRequestContext("corr-12345", "198.51.100.7"));

        db.Departments.Add(NewDepartment());
        await db.SaveChangesAsync();

        var audit = await db.AuditLogs.SingleAsync();

        audit.CorrelationId.Should().Be("corr-12345");
        audit.IpAddress.Should().Be("198.51.100.7");
    }

    [Fact]
    public async Task UpdatingARecord_ShouldRecordWhichFieldsChanged()
    {
        var db = Build();

        var department = NewDepartment();
        db.Departments.Add(department);
        await db.SaveChangesAsync();

        department.Name = "Computing Science";
        await db.SaveChangesAsync();

        var update = await db.AuditLogs.SingleAsync(a => a.Action == AuditAction.Updated);

        // The name is the point; the audit stamps this interceptor added itself are noise.
        update.ChangedFields.Should().Contain("Name");
        update.ChangedFields.Should().NotContain(nameof(Department.UpdatedAt));
        update.ChangedFields.Should().NotContain(nameof(Department.UpdatedBy));
    }
    [Fact]
    public async Task ASoftDelete_ShouldBeRecordedAsDeleted()
    {
        // This is the case the interceptor-ordering bug hid. EF runs SavingChanges interceptors in
        // REVERSE registration order, so the audit interceptor (registered first in DI) runs
        // BEFORE the soft-delete conversion (registered second). It therefore sees
        // EntityState.Deleted rather than Modified-with-IsDeleted, and files every business
        // deletion as HardDeleted. The row still looks plausible, which is what made this silent.
        var db = Build();

        var department = NewDepartment();
        db.Departments.Add(department);
        await db.SaveChangesAsync();

        db.Departments.Remove(department);
        await db.SaveChangesAsync();

        var audit = await db.AuditLogs
            .Where(a => a.Action != AuditAction.Created)
            .SingleAsync();

        audit.Action.Should().Be(
            AuditAction.Deleted,
            "a Remove() on a soft-deletable entity is a business deletion, not a hard one");
    }

    [Fact]
    public async Task AHardDeleteOfANonSoftDeletableRow_ShouldBeRecordedAsHardDeleted()
    {
        // RefreshToken does not implement ISoftDeletable, so removing one really is a hard
        // delete and must stay distinguishable from a business deletion.
        var db = Build();

        var token = new RefreshToken
        {
            UserId = Guid.NewGuid(),
            TokenHash = "hash-for-test",
            ExpiresAt = DateTime.UtcNow.AddDays(7),
            CreatedAtUtc = DateTime.UtcNow
        };

        db.RefreshTokens.Add(token);
        await db.SaveChangesAsync();

        db.RefreshTokens.Remove(token);
        await db.SaveChangesAsync();

        var audit = await db.AuditLogs
            .Where(a => a.EntityName == nameof(RefreshToken) && a.Action != AuditAction.Created)
            .SingleAsync();

        audit.Action.Should().Be(AuditAction.HardDeleted);
    }

    [Fact]
    public async Task SavingWithoutChanges_ShouldWriteNoAuditRow()
    {
        // A row describing a save that changed nothing is noise that makes the real events harder
        // to find.
        var db = Build();

        var department = NewDepartment();
        db.Departments.Add(department);
        await db.SaveChangesAsync();

        await db.SaveChangesAsync();

        (await db.AuditLogs.CountAsync()).Should().Be(1);
    }

    [Fact]
    public async Task TheInterceptor_ShouldNotAuditItself()
    {
        // Had AuditLog been auditable, every audit insert would generate another insert: the
        // table would grow by two rows per change and bury the entries anyone needs to read.
        var db = Build();

        db.Departments.Add(NewDepartment());
        await db.SaveChangesAsync();

        (await db.AuditLogs.CountAsync()).Should().Be(1);
        (await db.AuditLogs.SingleAsync()).EntityName.Should().NotBe(nameof(AuditLog));
    }

    [Fact]
    public async Task ABatchOfChanges_ShouldWriteOneRowEach()
    {
        var db = Build();

        db.Departments.Add(NewDepartment("CS"));
        db.Departments.Add(new Department { Code = "EE", Name = "Electrical", IsActive = true });

        await db.SaveChangesAsync();

        // The change tracker is snapshotted before audit rows are added; adding to it while
        // enumerating it would throw a collection-modified error here.
        (await db.AuditLogs.CountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task ANonInteractiveChange_ShouldRecordNoActor()
    {
        // A seed or background job has no signed-in user. The row must still be written â€” a null
        // actor is information, whereas a missing row is a gap in the trail.
        var db = Build(new StubCurrentUser(userId: null));

        db.Departments.Add(NewDepartment());
        await db.SaveChangesAsync();

        var audit = await db.AuditLogs.SingleAsync();

        audit.ActorId.Should().BeNull();
        audit.EntityName.Should().Be(nameof(Department));
    }

    [Fact]
    public void AuditLog_ShouldNotBeSoftDeletable()
    {
        // AuditLog does not implement ISoftDeletable, so it never picks up a query filter and can
        // never hide itself. An audit trail that can conceal its own entries is not evidence.
        typeof(SoftDeletableEntity).IsAssignableFrom(typeof(AuditLog))
            .Should().BeFalse();

        typeof(Domain.Common.ISoftDeletable).IsAssignableFrom(typeof(AuditLog))
            .Should().BeFalse();
    }
}
