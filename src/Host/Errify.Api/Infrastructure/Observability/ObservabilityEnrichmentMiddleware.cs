using System.Diagnostics;
using System.Security.Claims;
using Serilog.Context;

namespace Errify.Api.Infrastructure.Observability;

internal sealed class ObservabilityEnrichmentMiddleware
{
    private readonly RequestDelegate _next;

    public ObservabilityEnrichmentMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        string correlationId = CorrelationIdResolver.Resolve(context);
        string userId = context.User.FindFirst("sub")?.Value
            ?? context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? "anonymous";

        context.Response.OnStarting(() =>
        {
            if (!context.Response.Headers.ContainsKey(CorrelationIdResolver.HeaderName))
            {
                context.Response.Headers[CorrelationIdResolver.HeaderName] = correlationId;
            }

            return Task.CompletedTask;
        });

        Activity? activity = Activity.Current;
        if (activity is not null)
        {
            activity.SetTag("errify.correlation_id", correlationId);
            activity.SetTag("errify.user_id", userId);
        }

        using (LogContext.PushProperty("CorrelationId", correlationId))
        using (LogContext.PushProperty("UserId", userId))
        {
            await _next(context);
        }
    }
}
