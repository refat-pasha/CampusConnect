namespace CampusConnect.Web.Controllers.Api;

using CampusConnect.Application.DTOs.People;
using CampusConnect.Application.Interfaces;
using CampusConnect.Application.Services.People;
using CampusConnect.Domain.Common;
using CampusConnect.Infrastructure.Identity;
using CampusConnect.Web.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

/// <summary>
/// Student records over HTTP.
/// <para>
/// Authorisation uses the same named policies as the MVC screens, so the two entry points cannot
/// drift apart. Row-level ownership for a student reading their own record is resolved from
/// claims, never from the id in the URL.
/// </para>
/// </summary>
[Route("api/students")]
[Authorize(AuthenticationSchemes = JwtScheme)]
[EnableRateLimiting(ApiRateLimits.Default)]
public class StudentsController : ApiControllerBase
{
    internal const string JwtScheme =
        Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme;

    private readonly IStudentService _students;
    private readonly ICurrentUser _currentUser;

    public StudentsController(IStudentService students, ICurrentUser currentUser)
    {
        _students = students;
        _currentUser = currentUser;
    }

    /// <summary>A page of students. Staff only.</summary>
    [HttpGet]
    [Authorize(Policy = AppPolicies.ViewReports)]
    [ProducesResponseType(typeof(ApiResponse<IReadOnlyList<StudentDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetList(
        [FromQuery] ApiListQuery query,
        CancellationToken cancellationToken)
    {
        var page = await _students.GetPagedAsync(query.ToListQuery(), cancellationToken);

        return Success(page.Items, meta: MetaFor(page));
    }

    /// <summary>
    /// One student. A student may fetch their own record; staff may fetch any. The check is on the
    /// claim, so a student cannot read another student by changing the id in the URL.
    /// </summary>
    [HttpGet("{id:guid}")]
    // Must admit every role, not just staff. The nearest policies each exclude someone:
    // ViewReports excludes Student (so a student could not read their own record) and
    // StudentOnly excludes staff (so an administrator could not read any). Neither can express
    // "self or staff", which is exactly what this endpoint permits — so the policy only checks
    // that the caller holds a role, and the decision is made below from the claims.
    [Authorize(Policy = AppPolicies.AnyAuthenticatedUser)]
    [ProducesResponseType(typeof(ApiResponse<StudentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var student = await _students.GetByIdAsync(id, cancellationToken);

        if (student is null)
        {
            return Missing();
        }

        // Self-access is allowed regardless of role, so a student who also holds a staff role is
        // not blocked from their own record.
        var isSelf = _currentUser.StudentId == id;

        if (!isSelf && !IsStaff())
        {
            return Missing();
        }

        return Success(student);
    }

    /// <summary>
    /// Reported as 404 rather than 403 on purpose: a 403 would confirm the record exists, leaking
    /// one bit per probed id. This mirrors the services' own ownership rules.
    /// </summary>
    /// <summary>
    /// Reported as 404 rather than 403 on purpose: a 403 would confirm the record exists, leaking
    /// one bit per probed id. This mirrors the services' own ownership rules.
    /// </summary>
    private IActionResult Missing()
        => Failure(Result<StudentDto>.Failure(
            Error.NotFound("not_found", "No student exists with that id.")));

    /// <summary>Creates a student. Administrators only.</summary>
    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ProducesResponseType(typeof(ApiResponse<StudentDto>), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(
        [FromBody] StudentFormDto form,
        CancellationToken cancellationToken)
    {
        var result = await _students.CreateAsync(form, cancellationToken);

        if (result.IsFailure)
        {
            return Failure(result);
        }

        var created = result.Value!;

        // 201 with a Location header, so a client can follow the new resource without parsing
        // the response body for the id.
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, Success(created));
    }

    /// <summary>Updates a student. Administrators only.</summary>
    [HttpPut("{id:guid}")]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ProducesResponseType(typeof(ApiResponse<StudentDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid id,
        [FromBody] StudentFormDto form,
        CancellationToken cancellationToken)
    {
        var result = await _students.UpdateAsync(id, form, cancellationToken);

        return result.IsFailure ? Failure(result) : Success(result.Value!);
    }

    /// <summary>Soft deletes a student. Administrators only.</summary>
    [HttpDelete("{id:guid}")]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<object>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var result = await _students.DeleteAsync(id, cancellationToken);

        if (result.IsFailure)
        {
            return Failure(result);
        }

        // The body reports success rather than 204: a client using the envelope everywhere can
        // read one shape regardless of status, and 200 is used rather than 204 so the envelope
        // has somewhere to live.
        return Success(new { id }, $"Student {id} has been deleted.");
    }

    private bool IsStaff()
        => _currentUser.IsInRole(AppRoles.SuperAdmin)
           || _currentUser.IsInRole(AppRoles.Admin)
           || _currentUser.IsInRole(AppRoles.Registrar)
           || _currentUser.IsInRole(AppRoles.DepartmentAdmin)
           || _currentUser.IsInRole(AppRoles.FinanceOfficer);
}