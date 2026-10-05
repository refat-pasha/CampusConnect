namespace CampusConnect.Web.Contracts;

using CampusConnect.Web.Middleware;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

/// <summary>
/// Replaces ASP.NET Core's default validation response.
/// <para>
/// By default <c>[ApiController]</c> returns RFC 7807 <c>ProblemDetails</c> for a model-binding
/// failure, which is a different shape from the envelope every other error uses. A client would
/// then need two parsers: one for validation and one for everything else. This factory funnels
/// validation failures into the same envelope, so one branch in client code covers every failure.
/// </para>
/// </summary>
public static class ApiValidation
{
    /// <summary>
    /// Converts ModelState into <see cref="ApiError"/> values keyed by field name.
    /// </summary>
    public static List<ApiError> ToErrors(ModelStateDictionary modelState)
    {
        var errors = new List<ApiError>();

        foreach (var (field, entry) in modelState)
        {
            foreach (var error in entry.Errors)
            {
                errors.Add(new ApiError(
                    Code: "validation_error",

                    // AttemptedJsonBindingFailure carries a long generic message plus the raw
                    // exception. The underlying message is what a developer actually needs, so
                    // it is preferred when present.
                    Message: string.IsNullOrWhiteSpace(error.ErrorMessage)
                        ? "The value could not be parsed."
                        : error.ErrorMessage,
                    Field: string.IsNullOrWhiteSpace(field) ? null : field));
            }
        }

        return errors;
    }

    /// <summary>
    /// Builds the 400 action factory. Registered on <c>ApiBehaviorOptions</c> so it applies to
    /// every <c>[ApiController]</c> without per-controller configuration.
    /// </summary>
    public static Func<Microsoft.AspNetCore.Mvc.ActionContext, IActionResult> InvalidModelStateResponseFactory()
        => context => BuildBadRequest(context);

    private static IActionResult BuildBadRequest(Microsoft.AspNetCore.Mvc.ActionContext context)
    {
        var errors = ToErrors(context.ModelState);

        // A body that could not be deserialised at all produces a ModelState error but nothing
        // meaningful to report per-field, so a single message is emitted rather than an empty
        // list that would read as "no problems".
        if (errors.Count == 0)
        {
            errors.Add(new ApiError(
                "invalid_request",
                "The request body could not be read.",
                null));
        }

        var correlationId = context.HttpContext is { } http
            ? CorrelationIdMiddleware.GetCorrelationId(http)
            : null;

        return new ObjectResult(
            ApiResponse.Fail<object>(
                errors,
                "One or more validation errors occurred.",
                correlationId))
        {
            StatusCode = StatusCodes.Status400BadRequest
        };
    }
}