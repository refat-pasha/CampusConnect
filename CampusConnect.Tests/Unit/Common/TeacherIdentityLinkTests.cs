namespace CampusConnect.Tests.Unit.Common;

using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Domain.Entities.People;
using CampusConnect.Infrastructure.Data;
using CampusConnect.Infrastructure.Identity;
using FluentAssertions;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore;
using Xunit;

/// <summary>
/// Guards the id confusion that broke study materials in four separate places.
/// </summary>
/// <remarks>
/// <para>
/// There are two different "teacher ids" in this model and they are easy to conflate because
/// both are a <c>Guid</c> named something like <c>TeacherId</c>:
/// </para>
/// <list type="bullet">
/// <item><description>
/// <c>CourseOffering.TeacherId</c> — a real foreign key to the <c>Teacher</c> academic record.
/// </description></item>
/// <item><description>
/// <c>ApplicationUser.TeacherId</c> — a plain column on the identity table pointing at that same
/// record. Deliberately not a configured relationship: the identity store has no business owning
/// academic navigations, and the queries that need the link join on it explicitly.
/// </description></item>
/// </list>
/// <para>
/// Mixing them up compiles cleanly, type-checks perfectly, and silently never matches. That
/// produced a teacher section list that was always empty, an upload form reading "No sections",
/// downloads refused for the very teacher who owned the course, and a withdraw control that never
/// appeared. Nothing threw — the screens were simply blank.
/// </para>
/// </remarks>
public class TeacherIdentityLinkTests
{
    private static AppDbContext BuildContext()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"teacher-identity-{Guid.NewGuid()}")
            .Options;

        return new AppDbContext(options);
    }

    /// <summary>The entity type the named property's foreign key points at.</summary>
    private static Type PrincipalOf(IEntityType entity, string propertyName)
    {
        var property = entity.FindProperty(propertyName)!;

        return entity.GetForeignKeys()
            .Single(fk => fk.Properties.Contains(property))
            .PrincipalEntityType.ClrType;
    }

    [Fact]
    public void CourseOffering_TeacherId_IsAForeignKeyToTheTeacherRecord()
    {
        using var ctx = BuildContext();

        var offering = ctx.Model.FindEntityType(typeof(CourseOffering))!;

        offering.FindProperty(nameof(CourseOffering.TeacherId))!.IsForeignKey().Should().BeTrue();
        PrincipalOf(offering, nameof(CourseOffering.TeacherId)).Should().Be<Teacher>();
    }

    [Fact]
    public void ApplicationUser_TeacherId_IsALinkToTheSameTeacherRecord()
    {
        using var ctx = BuildContext();

        var user = ctx.Model.FindEntityType(typeof(ApplicationUser))!;
        var property = user.FindProperty(nameof(ApplicationUser.TeacherId))!;

        // Nullable because a student or a registrar has no teacher record. It is a plain column
        // on purpose, not a configured relationship.
        property.IsNullable.Should().BeTrue();
        property.ClrType.Should().Be<Guid?>();
    }

    [Fact]
    public void ApplicationUser_ShouldCarryBothAcademicLinks()
    {
        using var ctx = BuildContext();

        var user = ctx.Model.FindEntityType(typeof(ApplicationUser))!;

        // Enrolment checks join through StudentId for the same reason ownership joins through
        // TeacherId. Losing either one silently empties a screen.
        user.FindProperty(nameof(ApplicationUser.StudentId))!.ClrType.Should().Be<Guid?>();
        user.FindProperty(nameof(ApplicationUser.TeacherId))!.ClrType.Should().Be<Guid?>();
    }

    [Fact]
    public void NeitherAcademicLink_ShouldBeAnIdentityKey()
    {
        using var ctx = BuildContext();

        var user = ctx.Model.FindEntityType(typeof(ApplicationUser))!;

        // If either were ever reconfigured to point back at ApplicationUser, every ownership
        // query built on the current semantics would quietly become wrong — and this test exists
        // to make that change a deliberate one.
        user.GetForeignKeys()
            .Should().NotContain(fk => fk.Properties
                .Any(p => p.Name == nameof(ApplicationUser.TeacherId)
                       || p.Name == nameof(ApplicationUser.StudentId)));
    }

    [Fact]
    public void OfferingTeacherId_ShouldNotBeAKeyToApplicationUser()
    {
        using var ctx = BuildContext();

        var offering = ctx.Model.FindEntityType(typeof(CourseOffering))!;

        PrincipalOf(offering, nameof(CourseOffering.TeacherId))
            .Should().NotBe<ApplicationUser>(
                "the offering points at the academic record; only ApplicationUser.TeacherId " +
                "links back to the login");
    }
}
