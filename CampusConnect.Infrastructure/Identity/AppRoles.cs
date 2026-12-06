namespace CampusConnect.Infrastructure.Identity;

/// <summary>
/// The seven CampusConnect roles. Stored as strings in Identity so the role names stay
/// readable in the database and in claims.
/// </summary>
public static class AppRoles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string Admin = "Admin";
    public const string Registrar = "Registrar";
    public const string DepartmentAdmin = "DepartmentAdmin";
    public const string Teacher = "Teacher";
    public const string Student = "Student";
    public const string FinanceOfficer = "FinanceOfficer";

    public static readonly IReadOnlyList<string> All =
    [
        SuperAdmin,
        Admin,
        Registrar,
        DepartmentAdmin,
        Teacher,
        Student,
        FinanceOfficer
    ];

    /// <summary>Roles that are allowed to administer users and roles.</summary>
    public static readonly IReadOnlyList<string> UserAdministrators =
    [
        SuperAdmin,
        Admin
    ];
}