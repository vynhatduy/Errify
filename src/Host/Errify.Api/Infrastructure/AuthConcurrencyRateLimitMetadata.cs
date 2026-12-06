namespace Errify.Api.Infrastructure;

/// <summary>
/// Endpoint metadata enabling a global concurrency limiter partition alongside per-IP rate limiting policies.
/// </summary>
internal sealed record AuthConcurrencyRateLimitMetadata(string PolicyName);
