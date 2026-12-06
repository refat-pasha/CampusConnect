namespace CampusConnect.Web.Contracts;

using CampusConnect.Domain.Common;

/// <summary>One field-level or rule-level problem.</summary>
/// <param name="Field">
/// The offending property, or null for a whole-request problem such as a business rule.
/// </param>
public sealed record ApiError(string Code, string Message, string? Field = null);

/// <summary>
/// The single response shape every API endpoint returns.
/// <para>
/// One envelope for success and failure alike, so a client has exactly one branch to write
/// rather than one per status code. <c>data</c> is null on failure and <c>errors</c> is empty on
/// success, so both are always present and never ambiguous.
/// </para>
/// </summary>
public sealed record ApiResponse<T>
{
    public required bool Success { get; init; }

    public string? Message { get; init; }

    public T? Data { get; init; }

    public IReadOnlyList<ApiError> Errors { get; init; } = [];

    /// <summary>
    /// Present on every response so a user-reported failure can be traced to the server log
    /// without the client having to parse the message.
    /// </summary>
    public string? CorrelationId { get; init; }

    /// <summary>Page metadata, present only on paged endpoints.</summary>
    public PagedMeta? Meta { get; init; }
}

/// <summary>Paging metadata, so a client never has to parse it out of the payload.</summary>
public sealed record PagedMeta(
    int PageNumber,
    int PageSize,
    int TotalCount,
    int TotalPages,
    bool HasNext,
    bool HasPrevious);

public static class ApiResponse
{
    /// <summary>Builds a success envelope.</summary>
    public static ApiResponse<T> Ok<T>(
        T data,
        string? message = null,
        PagedMeta? meta = null,
        string? correlationId = null)
        => new ApiResponse<T>
        {
            Success = true,
            Message = message,
            Data = data,
            Meta = meta,
            CorrelationId = correlationId
        };

    /// <summary>Builds a failure envelope from a set of errors.</summary>
    public static ApiResponse<T> Fail<T>(
        IReadOnlyList<ApiError> errors,
        string? message = null,
        string? correlationId = null)
        => new ApiResponse<T>
        {
            Success = false,

            // A summary is derived when the caller does not supply one, so the field is never
            // blank in a response that declares itself a failure.
            Message = message ?? errors.FirstOrDefault()?.Message ?? "The request could not be completed.",
            Errors = errors,
            CorrelationId = correlationId
        };

    /// <summary>Builds a failure envelope from a single error.</summary>
    public static ApiResponse<T> Fail<T>(
        string code,
        string message,
        string? field = null,
        string? correlationId = null)
        => Fail<T>([new ApiError(code, message, field)], message, correlationId);
}