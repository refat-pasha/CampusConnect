using System.Net;
using System.Text.Json;
using CampusConnect.Domain.Common;
using CampusConnect.Domain.Exceptions;
using CampusConnect.Web.Middleware;

namespace CampusConnect.Web.Middleware;

/// <summary>
/// Converts exceptions into a single consistent response. Expected failures map to a
/// specific status code and a friendly message; anything unexpected returns a generic
/// message plus the correlation id, so stack traces are never shown to users.
/// </summary>
public sealed class GlobalExceptionHandlerMiddleware(
    RequestDelegate next,
    ILogger<GlobalExceptionHandlerMiddleware> logger)
{

private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    /// <summary>Client closed the request; there is no HttpStatusCode member for 499.</summary>
    private const HttpStatusCode ClientClosedRequest = (HttpStatusCode)499;
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception exception)
        {
            await HandleAsync(context, exception);
        }
    }

    private async Task HandleAsync(HttpContext context, Exception exception)
    {
        if (context.Response.HasStarted)
        {
            logger.LogWarning(exception, "Response already started; rethrowing.");
            throw exception;
        }

        var (statusCode, error) = Map(exception);
        var correlationId = CorrelationIdMiddleware.GetCorrelationId(context);

        if (statusCode >= HttpStatusCode.InternalServerError)
        {
            logger.LogError(exception, "Unhandled exception. CorrelationId={CorrelationId}", correlationId);
        }
        else
        {
            logger.LogWarning(
                exception, "Request failed with {StatusCode}. CorrelationId={CorrelationId}",
                (int)statusCode, correlationId);
        }

        context.Response.Clear();
        context.Response.StatusCode = (int)statusCode;
        context.Response.ContentType = "application/json; charset=utf-8";

        var payload = new
        {
            success = false,
            message = error.Message,
            correlationId,
            errors = new[] { new { code = error.Code, message = error.Message } }
        };

        await context.Response.WriteAsync(JsonSerializer.Serialize(payload, JsonOptions));
    }

    /// <summary>Maps an exception to its HTTP status and domain error.</summary>
    private static (HttpStatusCode Status, Error Error) Map(Exception exception) => exception switch
    {
        EntityNotFoundException notFound =>
            (HttpStatusCode.NotFound, notFound.Error),

        ConflictException conflict =>
            (HttpStatusCode.Conflict, conflict.Error),

        BusinessRuleException rule =>
            (HttpStatusCode.UnprocessableEntity, Error.Rule(
                "business_rule",
                rule.Errors.Count > 1
                    ? "One or more business rules were violated."
                    : rule.Errors[0].Message)),

        UnauthorizedAccessException =>
            (HttpStatusCode.Forbidden, Error.Forbidden("forbidden", "You are not allowed to perform this action.")),

        OperationCanceledException =>
            (ClientClosedRequest, Error.Rule("cancelled", "The request was cancelled.")),

        _ => (HttpStatusCode.InternalServerError, Error.Rule(
            "unexpected",
            "An unexpected error occurred. Please contact support with the reference below."))
    };
}