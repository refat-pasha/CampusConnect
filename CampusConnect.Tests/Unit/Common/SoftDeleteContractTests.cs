using CampusConnect.Domain.Common;
using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Domain.Entities.People;
using CampusConnect.Domain.Entities.System;
using FluentAssertions;
using Xunit;

// Aliased so the academic Program entity is not confused with System.Program,
// which is a top-level statement container in the test assembly.
using DegreeProgram = CampusConnect.Domain.Entities.Academics.Program;

namespace CampusConnect.Tests.Unit.Common;

/// <summary>
/// Regression guard for soft delete.
/// <para>
/// SoftDeletableEntity originally did not implement ISoftDeletable, so every "delete"
/// performed a real DELETE and the global query filter was never applied. Nothing failed
/// loudly — records simply vanished. These tests make the contract explicit.
/// </para>
/// </summary>
public class SoftDeleteContractTests
{
    public static TheoryData<Type> SoftDeletableEntities => new()
    {
        typeof(Department),
        typeof(DegreeProgram),
        typeof(Batch),
        typeof(Semester),
        typeof(Classroom),
        typeof(Course),
        typeof(CourseOffering),
        typeof(ClassSchedule),
        typeof(Student),
        typeof(Teacher)
    };

    [Theory]
    [MemberData(nameof(SoftDeletableEntities))]
    public void Entity_ShouldImplementISoftDeletable(Type entityType)
    {
        // If this fails, soft delete silently becomes a hard delete.
        typeof(ISoftDeletable).IsAssignableFrom(entityType)
            .Should().BeTrue($"{entityType.Name} must be recognised as soft-deletable");
    }

    [Fact]
    public void SoftDeletableEntity_ExposesTheInterfaceMembers()
    {
        typeof(SoftDeletableEntity).Should().Implement<ISoftDeletable>();
    }

    [Fact]
    public void SystemEntity_IsNotSoftDeletable()
    {
        // System/diagnostic records are intentionally excluded so they are never hidden
        // from audit views.
        typeof(ISoftDeletable).IsAssignableFrom(typeof(SystemSetting))
            .Should().BeFalse();
        typeof(ISoftDeletable).IsAssignableFrom(typeof(BackgroundJobLog))
            .Should().BeFalse();
    }

    [Fact]
    public void NewEntity_ShouldDefaultToNotDeleted()
    {
        var department = new Department { Code = "X", Name = "X" };

        department.IsDeleted.Should().BeFalse();
        department.DeletedAt.Should().BeNull();
        department.DeletedBy.Should().BeNull();
    }
}