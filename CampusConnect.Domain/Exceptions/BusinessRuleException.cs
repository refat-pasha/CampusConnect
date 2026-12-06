using CampusConnect.Domain.Common;

namespace CampusConnect.Domain.Exceptions;

/// <summary>
/// Raised when a business rule is violated. Carries every violation so the UI can show
/// a complete list instead of one message at a time.
/// </summary>
public class BusinessRuleException : Exception
{
    public BusinessRuleException(string message, IEnumerable<Error>? errors = null)
        : base(message)
    {
        Errors = errors?.ToList() ?? [Error.Rule("business_rule", message)];
    }

    public IReadOnlyList<Error> Errors { get; }
}