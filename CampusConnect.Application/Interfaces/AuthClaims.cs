namespace CampusConnect.Application.Interfaces;

/// <summary>
/// Custom claim types CampusConnect issues alongside the standard ones.
/// Declared here (not in the Web project) so the Infrastructure Identity layer can
/// build the principal without depending on the presentation layer.
/// </summary>
public static class AuthClaims
{
    /// <summary>Linked Student entity id.</summary>
    public const string StudentId = "student_id";

    /// <summary>Linked Teacher entity id.</summary>
    public const string TeacherId = "teacher_id";

    /// <summary>Department this user administers.</summary>
    public const string DepartmentId = "department_id";

    /// <summary>Unique token id, enabling per-token revocation.</summary>
    public const string TokenId = "jti";
}