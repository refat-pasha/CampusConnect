namespace CampusConnect.Domain.Common;

/// <summary>Machine-readable failure categories used by the API error envelope.</summary>
public enum ErrorType
{
    Validation,
    NotFound,
    Conflict,
    Forbidden,
    BusinessRule,
    Unexpected
}

/// <summary>A single failure detail: a code for clients and a message for humans.</summary>
public sealed record Error(string Code, string Message, ErrorType Type = ErrorType.BusinessRule)
{
    public static Error Validation(string code, string message) => new(code, message, ErrorType.Validation);
    public static Error NotFound(string code, string message) => new(code, message, ErrorType.NotFound);
    public static Error Conflict(string code, string message) => new(code, message, ErrorType.Conflict);
    public static Error Forbidden(string code, string message) => new(code, message, ErrorType.Forbidden);
    public static Error Rule(string code, string message) => new(code, message, ErrorType.BusinessRule);
}