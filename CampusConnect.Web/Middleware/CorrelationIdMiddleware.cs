using Microsoft.AspNetCore.Http;

namespace CampusConnect.Web.Middleware;

/// <summary>
/// Assigns a correlation id to every request (or reuses an inbound one) so a user-facing
/// error message can be traced to the exact log entries and audit rows for that request.
/// </summary>
public sealed class CorrelationIdMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Correlation-Id";

    private static readonly string ItemKey = "CampusConnect.CorrelationId";

    public async Task InvokeAsync(HttpContext context)
    {
        var correlationId = context.Request.Headers[HeaderName].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(correlationId) || correlationId.Length > 64)
        {
            correlationId = Guid.NewGuid().ToString("N");
        }

        context.Items[ItemKey] = correlationId;
        context.Response.Headers[HeaderName] = correlationId;

        using (Serilog.Context.LogContext.PushProperty("CorrelationId", correlationId))
        {
            await next(context);
        }
    }

    public static string GetCorrelationId(HttpContext context)
        => context.Items.TryGetValue(ItemKey, out var value) && value is string id ? id : "unknown";
}