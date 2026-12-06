using System.Text.RegularExpressions;
using Microsoft.Extensions.Primitives;

namespace Errify.Api.Infrastructure;

internal static partial class CorrelationIdResolver
{
    public const string HeaderName = "X-Correlation-Id";
    private const int MaxCorrelationIdLength = 64;

    public static string Resolve(HttpContext httpContext)
    {
        if (httpContext.Request.Headers.TryGetValue(HeaderName, out StringValues headerValues))
        {
            string? headerValue = headerValues.FirstOrDefault(static value => !string.IsNullOrWhiteSpace(value));
            if (!string.IsNullOrWhiteSpace(headerValue))
            {
                string trimmed = headerValue.Trim();
                if (trimmed.Length <= MaxCorrelationIdLength && SafeCorrelationIdRegex().IsMatch(trimmed))
                {
                    return trimmed;
                }
            }
        }

        return httpContext.TraceIdentifier;
    }

    [GeneratedRegex("^[A-Za-z0-9._:-]+$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeCorrelationIdRegex();
}
