namespace CampusConnect.Web.Contracts;

/// <summary>
/// Rate-limit policy names.
/// <para>
/// Referenced by constant rather than by string literal at the attribute. A typo in an attribute
/// argument is a compile error when it is a constant, but a runtime no-op when it is a bare
/// string — and a silently unthrottled endpoint looks exactly like a working one.
/// </para>
/// </summary>
public static class ApiRateLimits
{
    /// <summary>General ceiling for read and write endpoints.</summary>
    public const string Default = "api";

    /// <summary>Tight ceiling for credential endpoints, to slow password guessing.</summary>
    public const string Auth = "auth";
}