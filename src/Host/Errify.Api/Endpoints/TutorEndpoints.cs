using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Queries.StreamTutorChat;
using Errify.AIIntegration.Domain;
using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class TutorEndpoints
{
    public static RouteGroupBuilder MapTutorEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/tutor")
            .WithTags("AI Tutor")
            .RequireAuthorization();

        group.MapPost("/chat", ChatStreamAsync);

        return group;
    }

    private static async Task ChatStreamAsync(
        TutorChatHttpRequest request,
        IDispatcher dispatcher,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            httpContext.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return;
        }

        IAiUsageGuard? usageGuard = httpContext.RequestServices.GetService<IAiUsageGuard>();
        if (usageGuard is not null)
        {
            AiUsageDecision decision = await usageGuard.CheckAsync(AiFeature.Tutor, cancellationToken);
            if (!decision.IsAllowed && decision.Error is not null)
            {
                if (decision.RetryAfter is TimeSpan retryAfter)
                {
                    httpContext.Response.Headers.RetryAfter =
                        Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(System.Globalization.CultureInfo.InvariantCulture);
                }

                IResult limited = ProblemResultMapper.ToProblem(
                    decision.Error,
                    StatusCodes.Status429TooManyRequests,
                    "AI Usage Limit Exceeded",
                    httpContext);

                await limited.ExecuteAsync(httpContext);
                return;
            }
        }

        IReadOnlyList<TutorChatTurn>? history = request.History is { Count: > 0 }
            ? request.History
                .Where(static h => !string.IsNullOrWhiteSpace(h.Content))
                .Select(static h => new TutorChatTurn(h.Role, h.Content))
                .ToList()
            : null;

        Result<TutorStreamResponse> result = await dispatcher.SendAsync(
            new StreamTutorChatQuery(userId, request.SessionId, request.QuestionId, request.Message, history),
            cancellationToken);

        if (result.IsFailure)
        {
            int statusCode = result.Error == TutorErrors.QuestionNotFound
                ? StatusCodes.Status404NotFound
                : StatusCodes.Status400BadRequest;

            IResult problem = ProblemResultMapper.ToProblem(
                result.Error,
                statusCode,
                "Tutor Request Failed",
                httpContext);

            await problem.ExecuteAsync(httpContext);
            return;
        }

        httpContext.Response.StatusCode = StatusCodes.Status200OK;
        httpContext.Response.Headers.ContentType = "text/event-stream; charset=utf-8";
        httpContext.Response.Headers.CacheControl = "no-cache";
        httpContext.Response.Headers["X-Accel-Buffering"] = "no";

        // Send an immediate SSE comment so reverse proxies flush headers immediately.
        await httpContext.Response.WriteAsync(": connected\n\n", cancellationToken);
        await httpContext.Response.Body.FlushAsync(cancellationToken);

        try
        {
            await foreach (string chunk in result.Value.Chunks.WithCancellation(cancellationToken))
            {
                string normalized = chunk.Replace("\r", string.Empty, StringComparison.Ordinal)
                    .Replace("\n", "\\n", StringComparison.Ordinal);

                await httpContext.Response.WriteAsync($"data: {normalized}\n\n", cancellationToken);
                await httpContext.Response.Body.FlushAsync(cancellationToken);
            }

            await httpContext.Response.WriteAsync("event: done\ndata: [DONE]\n\n", cancellationToken);
            await httpContext.Response.Body.FlushAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Client disconnected or cancelled stream intentionally.
        }
        catch (Exception)
        {
            const string errMsg = "Luồng phản hồi từ Gia sư AI tạm thời bị gián đoạn. Vui lòng thử lại.";
            if (!cancellationToken.IsCancellationRequested)
            {
                await httpContext.Response.WriteAsync($"event: error\ndata: {errMsg}\n\n", CancellationToken.None);
                await httpContext.Response.Body.FlushAsync(CancellationToken.None);
            }
        }
    }

    private sealed record TutorChatTurnHttpDto(string Role, string Content);

    private sealed record TutorChatHttpRequest(
        Guid SessionId,
        Guid QuestionId,
        string Message,
        IReadOnlyList<TutorChatTurnHttpDto>? History = null);
}
