namespace CampusConnect.Tests.Integration;

using CampusConnect.Application.Interfaces;
using CampusConnect.Domain.Entities.Academics;
using CampusConnect.Domain.Entities.People;
using CampusConnect.Infrastructure.Data;
using CampusConnect.Infrastructure.Identity;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Net;
using System.Text.Json;
using Xunit;

/// <summary>
/// The role → endpoint authorization matrix, exercised through the real pipeline.
/// <para>
/// Phase 14 shipped three authorization bugs, every one of them "the policy admits the wrong set",
/// and every one invisible until the endpoint was actually called as that role. None would be
/// caught by a unit test, because the policy string on an attribute is not the behaviour — the
/// policy's contents and the action's own checks together are.
/// </para>
/// <para>
/// This is the highest-value test in the suite for that reason: it is a table of "who may do
/// what", and a regression in any cell fails a named test rather than surfacing as a support
/// ticket.
/// </para>
/// </summary>
public class ApiAuthorizationTests : IClassFixture<ApiFactory>
{
    private readonly ApiFactory _factory;

    public ApiAuthorizationTests(ApiFactory factory) => _factory = factory;

    /// <summary>Creates a user holding one role and returns a client already carrying its token.</summary>
    private async Task<HttpClient> ClientForRoleAsync(string role, Guid? studentId = null)
    {
        await _factory.SeedRolesAsync();

        var email = $"{role.ToLowerInvariant()}-{Guid.NewGuid()}@test.local";

        using var scope = _factory.Services.CreateScope();

        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = email,
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            NormalizedUserName = email.ToUpperInvariant(),
            EmailConfirmed = true,
            IsActive = true,
            FullName = role,
            StudentId = studentId,
            SecurityStamp = Guid.NewGuid().ToString()
        };

        var created = await users.CreateAsync(user, ApiFactory.TestPassword);
        created.Succeeded.Should().BeTrue(
            string.Join("; ", created.Errors.Select(e => e.Description)));

        await users.AddToRoleAsync(user, role);

        // The student_id claim is emitted by ScopeClaimsTransformation, which reads this field.
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().SaveChangesAsync();

        var token = await LoginAsync(email);

        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        return client;
    }

    private async Task<string> LoginAsync(string email)
    {
        var response = await _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = ApiFactory.TestPassword
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK, "the fixture must be able to sign in");

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        return body.GetProperty("accessToken").GetString()!;
    }

    /// <summary>Inserts a student so list endpoints have something to return.</summary>
    private async Task<Student> SeedStudentAsync()
    {
        using var scope = _factory.Services.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var department = new Department
        {
            Code = $"D{Guid.NewGuid():N}"[..12],
            Name = "Test Department"
        };

        db.Departments.Add(department);

        var program = new Domain.Entities.Academics.Program
        {
            Code = $"P{Guid.NewGuid():N}"[..12],
            Name = "Test Program",
            DepartmentId = department.Id,
            Level = Domain.Enums.ProgramLevel.Undergraduate
        };

        db.Programs.Add(program);

        var batch = new Domain.Entities.Academics.Batch
        {
            Code = $"B{Guid.NewGuid():N}"[..12],
            Name = "Test Batch",
            ProgramId = program.Id,
            AdmissionDate = new DateOnly(2026, 1, 1)
        };

        db.Batches.Add(batch);

        var student = new Student
        {
            StudentNumber = $"S{Guid.NewGuid():N}"[..12],
            FirstName = "Test",
            LastName = "Student",
            DepartmentId = department.Id,
            ProgramId = program.Id,
            BatchId = batch.Id,
            AdmissionDate = new DateOnly(2026, 1, 1)
        };

        db.Students.Add(student);
        await db.SaveChangesAsync();

        return student;
    }
    // ---- The role → endpoint matrix -------------------------------------------------

    [Theory]
    [InlineData(AppRoles.SuperAdmin)]
    [InlineData(AppRoles.Admin)]
    [InlineData(AppRoles.Registrar)]
    [InlineData(AppRoles.DepartmentAdmin)]
    [InlineData(AppRoles.Teacher)]
    [InlineData(AppRoles.FinanceOfficer)]
    public async Task StaffRoles_ShouldBeAbleToListStudents(string role)
    {
        await SeedStudentAsync();

        var client = await ClientForRoleAsync(role);

        var response = await client.GetAsync("/api/students");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Student_ShouldNotBeAbleToListEveryStudent()
    {
        // A student listing the whole cohort is a data-exfiltration route, not a convenience.
        await SeedStudentAsync();

        var client = await ClientForRoleAsync(AppRoles.Student);

        var response = await client.GetAsync("/api/students");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Student_ShouldBeAbleToReadTheirOwnRecord()
    {
        // This is the case that was broken: the endpoint used ViewReports, which excludes
        // Student, so a student was refused their own data.
        var student = await SeedStudentAsync();

        var client = await ClientForRoleAsync(AppRoles.Student, student.Id);

        var response = await client.GetAsync($"/api/students/{student.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var body = await response.Content.ReadFromJsonAsync<JsonElement>();

        body.GetProperty("data").GetProperty("id").GetGuid().Should().Be(student.Id);
    }

    [Fact]
    public async Task Student_ShouldNotBeAbleToReadAnotherStudent()
    {
        // Reported as 404 rather than 403: a 403 confirms the record exists, leaking one bit per
        // probed id.
        var own = await SeedStudentAsync();
        var other = await SeedStudentAsync();

        var client = await ClientForRoleAsync(AppRoles.Student, own.Id);

        var response = await client.GetAsync($"/api/students/{other.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData(AppRoles.SuperAdmin)]
    [InlineData(AppRoles.Admin)]
    [InlineData(AppRoles.Registrar)]
    [InlineData(AppRoles.DepartmentAdmin)]
    public async Task StaffRoles_ShouldBeAbleToReadAnyStudent(string role)
    {
        // The counterpart to the case above: staff are not restricted to their own record.
        var student = await SeedStudentAsync();

        var client = await ClientForRoleAsync(role);

        var response = await client.GetAsync($"/api/students/{student.Id}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData(AppRoles.SuperAdmin)]
    [InlineData(AppRoles.Admin)]
    [InlineData(AppRoles.Registrar)]
    [InlineData(AppRoles.DepartmentAdmin)]
    [InlineData(AppRoles.Teacher)]
    [InlineData(AppRoles.FinanceOfficer)]
    [InlineData(AppRoles.Student)]
    public async Task EveryRole_ShouldReachItsOwnDashboard(string role)
    {
        // Every role has a legitimate dashboard. This was broken for Student, which used a
        // staff-only policy.
        var client = await ClientForRoleAsync(role);

        var response = await client.GetAsync("/api/dashboard");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task AdminOnly_ShouldGateStudentCreation()
    {
        var student = await SeedStudentAsync();

        var payload = new
        {
            studentNumber = $"S{Guid.NewGuid():N}"[..12],
            firstName = "New",
            lastName = "Student",
            departmentId = student.DepartmentId,
            programId = student.ProgramId,
            batchId = student.BatchId,
            admissionDate = "2026-01-01"
        };

        var asTeacher = await ClientForRoleAsync(AppRoles.Teacher);
        (await asTeacher.PostAsJsonAsync("/api/students", payload))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var asAdmin = await ClientForRoleAsync(AppRoles.Admin);
        var response = await asAdmin.PostAsJsonAsync("/api/students", payload);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }
}
