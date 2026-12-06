namespace CampusConnect.Web.Controllers.Api;

using CampusConnect.Domain.Common;
using CampusConnect.Web.Contracts;
using CampusConnect.Web.Middleware;
using Microsoft.AspNetCore.Mvc;

/// <summary>
/// Shared plumbing for API controllers: envelope construction, paging metadata, and the mapping
/// from a domain <see cref="Result{T}"/> to an HTTP status.
/// <para>
/// Centralised so a controller action reads as "call the service, return the result" and never
/// has to decide a status code itself. That matters because getting the mapping subtly wrong in
/// one place — returning 400 where every other endpoint returns 409, say — is invisible in review
/// and inconsistent for every client.
/// </para>
/// </summary>
[ApiController]
[Produces("application/json")]
public abstract class ApiControllerBase : ControllerBase
{
    /// <summary>Wraps a value in a success envelope, stamping the current correlation id.</summary>
    protected IActionResult Success<T>(
        T data,
        string? message = null,
        PagedMeta? meta = null)
        => Ok(ApiResponse.Ok(data, message, meta, CorrelationId()));

    /// <summary>
    /// Converts a failed <see cref="Result{T}"/> into the right status and envelope.
    /// Status comes from the error's own category, so the service decides the semantics and the
    /// controller only reports them.
    /// </summary>
    protected IActionResult Failure<T>(Result<T> result)
    {
        if (result.IsSuccess)
        {
            // Calling this with a success is a programming error, not a client error. Throwing
            // surfaces it in development rather than returning a misleading 200.
            throw new InvalidOperationException(
                "Failure() was called with a successful result. Use Success() instead.");
        }

        var error = result.Error!;

        var apiError = new ApiError(error.Code, error.Message);

        var response = ApiResponse.Fail<object>(
            [apiError],
            error.Message,
            CorrelationId());

        return StatusCode(StatusFor(error.Type), response);
    }

    /// <summary>Converts a failed <see cref="Result"/> (no payload) into the right status and envelope.</summary>
    protected IActionResult Failure(Result result)
    {
        if (result.IsSuccess)
        {
            throw new InvalidOperationException(
                "Failure() was called with a successful result. Use Success() instead.");
        }

        var error = result.Error!;

        return StatusCode(
            StatusFor(error.Type),
            ApiResponse.Fail<object>(
                [new ApiError(error.Code, error.Message)],
                error.Message,
                CorrelationId()));
    }

    /// <summary>
    /// Maps an error category to an HTTP status.
    /// <list type="bullet">
    /// <item>NotFound → 404, Conflict → 409, Forbidden → 403, Validation → 400,
    /// BusinessRule → 422.</item>
    /// <item>Unexpected → 500.</item>
    /// </list>
    /// 422 is used for a business rule rather than 400 because the request was well-formed and the
    /// server understood it; it was the state of the data that made it unacceptable.
    /// </summary>
    private static int StatusFor(ErrorType type) => type switch
    {
        ErrorType.Validation => StatusCodes.Status400BadRequest,
        ErrorType.NotFound => StatusCodes.Status404NotFound,
        ErrorType.Conflict => StatusCodes.Status409Conflict,
        ErrorType.Forbidden => StatusCodes.Status403Forbidden,
        ErrorType.BusinessRule => StatusCodes.Status422UnprocessableEntity,
        _ => StatusCodes.Status500InternalServerError
    };

    /// <summary>Builds paging metadata from a service result.</summary>
    protected static PagedMeta MetaFor<T>(PagedResult<T> page)
        => new(
            page.PageNumber,
            page.PageSize,
            page.TotalCount,
            page.TotalPages,
            page.HasNext,
            page.HasPrevious);

    private string? CorrelationId()
        => CorrelationIdMiddleware.GetCorrelationId(HttpContext);
}