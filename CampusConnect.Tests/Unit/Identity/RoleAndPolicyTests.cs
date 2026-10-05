namespace CampusConnect.Tests.Unit.Identity;

using CampusConnect.Infrastructure.Identity;
using FluentAssertions;
using Microsoft.AspNetCore.Authorization.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

/// <summary>
/// Guards the role and policy catalogue. These constants drive every authorization
/// decision in the system, so an accidental rename or removal must fail the build.
/// </summary>
public class RoleAndPolicyTests
{
    [Fact]
    public void AllRoles_ShouldContainTheSevenRequiredRoles()
    {
        AppRoles.All.Should().BeEquivalentTo(
        [
            "SuperAdmin",
            "Admin",
            "Registrar",
            "DepartmentAdmin",
            "Teacher",
            "Student",
            "FinanceOfficer"
        ]);
    }

    [Fact]
    public void AppRoles_ShouldHaveNoDuplicates()
        => AppRoles.All.Should().OnlyHaveUniqueItems();

    [Fact]
    public void EveryRoleName_ShouldBeNonEmpty()
        => AppRoles.All.Should().OnlyContain(role => !string.IsNullOrWhiteSpace(role));

    [Fact]
    public void UserAdministrators_ShouldBeLimitedToSuperAdminAndAdmin()
        => AppRoles.UserAdministrators.Should().BeEquivalentTo([AppRoles.SuperAdmin, AppRoles.Admin]);

    [Theory]
    [InlineData(AppPolicies.SuperAdminOnly)]
    [InlineData(AppPolicies.AdminOnly)]
    [InlineData(AppPolicies.RegistrarOnly)]
    [InlineData(AppPolicies.FinanceOnly)]
    [InlineData(AppPolicies.DepartmentAdminOnly)]
    [InlineData(AppPolicies.TeacherOnly)]
    [InlineData(AppPolicies.StudentOnly)]
    [InlineData(AppPolicies.AcademicStaff)]
    [InlineData(AppPolicies.ManageUsers)]
    [InlineData(AppPolicies.ViewAudit)]
    [InlineData(AppPolicies.ManageFees)]
    [InlineData(AppPolicies.PublishResults)]
    [InlineData(AppPolicies.ManageSchedule)]
    [InlineData(AppPolicies.ViewReports)]
    [InlineData(AppPolicies.AnyAuthenticatedUser)]
    public void PolicyNames_ShouldBeNonEmpty(string policy)
        => policy.Should().NotBeNullOrWhiteSpace();

    /// <summary>
    /// Guards the policy that admits every role. The endpoints using it (the dashboard) resolve
    /// their content per role, so a role missing from this policy silently loses access to
    /// something it should be able to read — the kind of break that only surfaces as a 403 for
    /// one kind of user.
    /// <para>
    /// This builds the real authorization options rather than reflecting over constants, because
    /// the thing that can go wrong is the registration in
    /// <c>AuthorizationServiceCollectionExtensions</c> drifting from <c>AppRoles.All</c>.
    /// </para>
    /// </summary>
    [Fact]
    public void AnyAuthenticatedUser_ShouldAdmitEveryDefinedRole()
    {
        var services = new ServiceCollection();

        services.AddLogging();
        services.AddCampusConnectAuthorization();

        using var provider = services.BuildServiceProvider();

        var options = provider
            .GetRequiredService<IOptions<AuthorizationOptions>>()
            .Value;

        var policy = options.GetPolicy(AppPolicies.AnyAuthenticatedUser);

        policy.Should().NotBeNull("the API dashboard endpoint references this policy by constant");

        var admitted = policy!.Requirements
            .OfType<RolesAuthorizationRequirement>()
            .SelectMany(r => r.AllowedRoles)
            .ToList();

        // Every role in the catalogue, not a hand-copied subset: a role added to AppRoles.All
        // without being added to the policy is exactly the regression this catches.
        admitted.Should().BeEquivalentTo(AppRoles.All);
    }

    [Fact]
    public void AppPolicies_ShouldDeclareBothRoleAndScopePolicies()
    {
        // A sanity check that the catalogue the endpoint attributes reference actually exists.
        typeof(AppPolicies)
            .GetField(nameof(AppPolicies.AnyAuthenticatedUser))
            .Should().NotBeNull("the API controllers reference this policy by constant");

        typeof(AppPolicies)
            .GetField(nameof(AppPolicies.ViewReports))
            .Should().NotBeNull();
    }
}
