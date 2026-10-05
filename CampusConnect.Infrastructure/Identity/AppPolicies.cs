namespace CampusConnect.Infrastructure.Identity;

/// <summary>
/// Named authorization policies. Controllers reference these constants instead of
/// embedding role strings, so permissions stay visible, greppable and testable.
/// </summary>
public static class AppPolicies
{
    public const string SuperAdminOnly = "SuperAdminOnly";
    public const string AdminOnly = "AdminOnly";
    public const string RegistrarOnly = "RegistrarOnly";
    public const string FinanceOnly = "FinanceOnly";
    public const string DepartmentAdminOnly = "DepartmentAdminOnly";
    public const string TeacherOnly = "TeacherOnly";
    public const string StudentOnly = "StudentOnly";

    /// <summary>Staff that can view academic analytics but not finance data.</summary>
    public const string AcademicStaff = "AcademicStaff";

    /// <summary>
    /// Every one of the seven roles.
    /// <para>
    /// Needed by endpoints whose content is scoped by role rather than by role: the dashboard
    /// resolves which variant to build from the claims, and every role has a legitimate one.
    /// The two nearest policies each cover only part of the set — <c>ViewReports</c> excludes
    /// Student, <c>StudentOnly</c> excludes everyone else — so either would 403 a valid caller.
    /// </para>
    /// </summary>
    public const string AnyAuthenticatedUser = "AnyAuthenticatedUser";

    public const string ManageUsers = "ManageUsers";
    public const string ViewAudit = "ViewAudit";
    public const string ManageFees = "ManageFees";
    public const string PublishResults = "PublishResults";
    public const string ManageSchedule = "ManageSchedule";
    public const string ViewReports = "ViewReports";
}