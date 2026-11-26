using Errify.SharedKernel.Results;

namespace Errify.Api.Infrastructure;

internal static class ProblemResultMapper
{
    public static IResult ToProblem(Error error, int statusCode, string title, HttpContext httpContext)
    {
        string correlationId = CorrelationIdResolver.Resolve(httpContext);
        httpContext.Response.Headers[CorrelationIdResolver.HeaderName] = correlationId;

        return Results.Problem(
            detail: error.Message,
            instance: httpContext.Request.Path.Value,
            statusCode: statusCode,
            title: title,
            type: $"https://httpstatuses.io/{statusCode}",
            extensions: new Dictionary<string, object?>
            {
                ["errorCode"] = error.Code,
                ["correlationId"] = correlationId
            });
    }
}
