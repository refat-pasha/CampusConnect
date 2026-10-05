namespace CampusConnect.Tests.Unit.Common;

using CampusConnect.Domain.Entities.Communication;
using CampusConnect.Domain.Entities.System;
using CampusConnect.Infrastructure.Data;
using FluentAssertions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore;
using Xunit;

/// <summary>
/// Guards the shape of the EF model rather than any one query's result.
/// <para>
/// The shadow foreign key caught here was completely silent. NoticeRead declared a
/// <c>NoticeId</c> property and <c>Notice</c> declared a <c>Reads</c> collection, but the
/// relationship was configured with a bare <c>WithMany()</c>. EF therefore invented a second
/// foreign key (<c>NoticeId1</c>), rows landed in that shadow column, and every read-state
/// query filtered on the real <c>NoticeId</c> — so no notice could ever be marked read and the
/// unread badge would never fall. Nothing failed; the feature simply did not work.
/// </para>
/// </summary>
public class ModelShapeContractTests
{
    private static IEntityType GetEntity<T>(AppDbContext context)
        => context.Model.FindEntityType(typeof(T))!;

    private static AppDbContext BuildContext()
    {
        // The model is only inspected, never queried, so the in-memory provider is enough and
        // avoids pulling a second relational provider into the test project.
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"model-shape-{Guid.NewGuid()}")
            .Options;

        return new AppDbContext(options);
    }

    [Fact]
    public void NoticeRead_ShouldHaveExactlyOneForeignKey_AndItShouldBeNoticeId()
    {
        using var context = BuildContext();
        var entity = GetEntity<NoticeRead>(context);

        var foreignKeys = entity.GetForeignKeys().ToList();

        // A second FK on the same pair is the signature of a mis-declared inverse navigation.
        foreignKeys.Should().ContainSingle();

        var key = foreignKeys[0];
        key.Properties.Should().ContainSingle();
        key.Properties.Single().Name.Should().Be(nameof(NoticeRead.NoticeId));
    }

    [Fact]
    public void NoEntity_ShouldDeclareAShadowForeignKeyProperty()
    {
        using var context = BuildContext();

        var shadowForeignKeys = context.Model.GetEntityTypes()
            .SelectMany(e => e.GetForeignKeys())
            .Where(fk => fk.Properties.Any(p => p.IsShadowProperty()))
            .Select(fk => $"{fk.DeclaringEntityType.ClrType.Name} -> " +
                          string.Join(", ", fk.Properties.Select(p => p.Name)))
            .ToList();

        // A shadow FK is almost always an accident of configuration rather than a decision:
        // it duplicates a property the entity already has, and queries written against the
        // real property then read a column nothing ever writes to.
        shadowForeignKeys.Should().BeEmpty(
            "every relationship should map to a declared property on the entity");
    }

    [Fact]
    public void MoneyColumns_ShouldUseDecimalPrecision_NotFloat()
    {
        using var context = BuildContext();
        var properties = context.Model.GetEntityTypes()
            .SelectMany(e => e.GetProperties())
            .Where(p => p.ClrType == typeof(decimal))
            .ToList();

        properties.Should().NotBeEmpty();

        var missing = properties
            .Where(p => p.GetPrecision() is null)
            .Select(p => $"{p.DeclaringType.Name}.{p.Name}")
            .ToList();

        missing.Should().BeEmpty(
            "every decimal property needs explicit precision and scale");
    }

    [Fact]
    public void SoftDeletableEntities_ShouldAllExposeTheQueryFilter()
    {
        using var context = BuildContext();

        var unfiltered = context.Model.GetEntityTypes()
            .Where(t => typeof(Domain.Common.ISoftDeletable).IsAssignableFrom(t.ClrType))
            .Where(t => t.GetDeclaredQueryFilters().Count == 0)
            .Select(t => t.ClrType.Name)
            .ToList();

        unfiltered.Should().BeEmpty(
            "a soft-deletable entity without a query filter is silently visible after deletion");
    }

    /// <summary>
    /// The audit trail has to be evidence, which constrains its shape in ways no other entity
    /// does. These three failures would each be silent: the trail would keep working while being
    /// unable to record a deletion, able to hide its own rows, or able to grow a row describing a
    /// row describing a row.
    /// </summary>
    [Fact]
    public void AuditLog_ShouldNotBeSoftDeletable_SoEntriesCannotBeHidden()
    {
        using var context = BuildContext();

        var audit = GetEntity<AuditLog>(context);

        // Implementing ISoftDeletable would add a global query filter, which would let an audit
        // row vanish from the viewer while remaining in the table.
        typeof(Domain.Common.ISoftDeletable).IsAssignableFrom(typeof(AuditLog))
            .Should().BeFalse("an audit trail that can hide its own entries is not evidence");

        audit.GetDeclaredQueryFilters().Should().BeEmpty();
    }

    [Fact]
    public void AuditLog_ShouldNotBeAuditable_SoItDoesNotRecordItself()
    {
        using var context = BuildContext();

        // AuditSaveChangesInterceptor stamps and logs every AuditableEntity. If AuditLog were
        // one, every audit insert would generate another audit insert — infinite recursion, and
        // a table growing by two rows for every change it exists to record.
        typeof(Domain.Common.AuditableEntity).IsAssignableFrom(typeof(AuditLog))
            .Should().BeFalse("an audit row that is itself auditable grows the table without bound");

        typeof(Domain.Common.IImmutableHistory).IsAssignableFrom(typeof(AuditLog))
            .Should().BeTrue("the marker documents that these rows are never edited");
    }

    [Fact]
    public void AuditLog_ShouldCarryTheColumnsAnInvestigationNeeds()
    {
        using var context = BuildContext();

        var properties = GetEntity<AuditLog>(context).GetProperties()
            .Select(p => p.Name)
            .ToList();

        // The roadmap's verification step is "writes a row with actor, entity, id, IP and
        // correlation id". Each of these maps to a column, so a rename breaks that promise.
        properties.Should().Contain(new[]
        {
            nameof(AuditLog.ActorId),
            nameof(AuditLog.EntityName),
            nameof(AuditLog.EntityId),
            nameof(AuditLog.IpAddress),
            nameof(AuditLog.CorrelationId),
            nameof(AuditLog.OccurredAt)
        });
    }
}
