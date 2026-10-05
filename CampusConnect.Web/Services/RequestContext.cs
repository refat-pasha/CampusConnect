namespace CampusConnect.Web.Services;

using CampusConnect.Application.Interfaces;
using CampusConnect.Web.Middleware;
using Microsoft.AspNetCore.Http;

/// <summary>
/// Supplies the transport details an audit row records: which request it belongs to and where
/// the call came from.
/// <para>
/// Every member tolerates a null <see cref="HttpContext"/>, because seeding and background work
/// resolve these services with no request in flight. That is why <see cref="IsAvailable"/>
/// exists: audit code asks whether it is recording an interactive action or an automated one.
/// </para>
/// </summary>
public sealed class RequestContext(IHttpContextAccessor httpContextAccessor) : IRequestContext
{
    private HttpContext? HttpContext => httpContextAccessor.HttpContext;

    public bool IsAvailable => HttpContext is not null;

    public string? CorrelationId
        => HttpContext is { } context ? CorrelationIdMiddleware.GetCorrelationId(context) : null;

    /// <summary>
    /// Client IP, preferring the forwarded header when a reverse proxy is in front of the app.
    /// Falls back to the socket address, which is the proxy's own IP when one is present — so
    /// the forwarded header is only trusted because this application is not intended to be
    /// reachable directly in a proxied deployment.
    /// </summary>
    public string? IpAddress
    {
        get
        {
            if (HttpContext is not { } context)
            {
                return null;
            }

            var forwarded = context.Request.Headers["X-Forwarded-For"].FirstOrDefault();

            if (!string.IsNullOrWhiteSpace(forwarded))
            {
                // A chain is "client, proxy1, proxy2"; the client is the first entry.
                var first = forwarded.Split(',')[0].Trim();

                if (first.Length > 0)
                {
                    return first;
                }
            }

            return context.Connection.RemoteIpAddress?.ToString();
        }
    }
}