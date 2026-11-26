using Microsoft.Extensions.Primitives;

namespace Errify.Api.Infrastructure;

internal static class CorrelationIdResolver
{
    public const string HeaderName = "X-Correlation-Id";

    public static string Resolve(HttpContext httpContext)
    {
        if (httpContext.Request.Headers.TryGetValue(HeaderName, out StringValues headerValues))
        {
            string? headerValue = headerValues.FirstOrDefault(static value => !string.IsNullOrWhiteSpace(value));
            if (!string.IsNullOrWhiteSpace(headerValue))
            {
                return headerValue.Trim();
            }
        }

        return httpContext.TraceIdentifier;
    }
}
