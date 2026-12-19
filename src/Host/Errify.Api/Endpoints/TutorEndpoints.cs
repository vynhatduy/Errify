using System.Text;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Queries.StreamTutorChat;
using Errify.AIIntegration.Domain;
using Errify.Api.Infrastructure;
using Errify.Api.Infrastructure.Auth;
using Errify.Gamification.Contracts;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Exceptions;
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

        group.MapGet("/conversations", GetConversationsAsync);
        group.MapGet("/conversations/{conversationId:guid}", GetConversationDetailAsync);
        group.MapPost("/conversations", CreateConversationAsync);
        group.MapDelete("/conversations/{conversationId:guid}", DeleteConversationAsync);

        group.MapGet("/study-cards", GetStudyCardsAsync);
        group.MapPost("/study-cards", SaveStudyCardAsync);
        group.MapPost("/study-cards/{cardId:guid}/review", ReviewStudyCardAsync);
        group.MapDelete("/study-cards/{cardId:guid}", DeleteStudyCardAsync);

        group.MapGet("/reminder", GetReminderAsync);
        group.MapPut("/reminder", UpdateReminderAsync);

        group.MapGet("/daily-plan/today", GetDailyPlanAsync);
        group.MapPost("/daily-plan/extra-question", GetExtraPracticeQuestionAsync);
        group.MapPost("/daily-plan/submit-practice", SubmitDailyPlanPracticeAsync);
        group.MapPost("/daily-plan/complete", CompleteDailyPlanAsync);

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

        ITutorWorkspaceService? workspaceService = httpContext.RequestServices.GetService<ITutorWorkspaceService>();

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

        if (history is null && workspaceService is not null && request.ConversationId is Guid convId && convId != Guid.Empty)
        {
            TutorConversationDetailDto? existingConv = await workspaceService
                .GetConversationAsync(userId, convId, cancellationToken);
            if (existingConv is { Messages.Count: > 0 })
            {
                history = existingConv.Messages
                    .TakeLast(16)
                    .Select(static m => new TutorChatTurn(m.Role, m.Content))
                    .ToList();
            }
        }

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

        await httpContext.Response.WriteAsync(": connected\n\n", cancellationToken);
        await httpContext.Response.Body.FlushAsync(cancellationToken);

        var fullReply = new StringBuilder();
        try
        {
            await foreach (string chunk in result.Value.Chunks.WithCancellation(cancellationToken))
            {
                fullReply.Append(chunk);
                string normalized = chunk.Replace("\r", string.Empty, StringComparison.Ordinal)
                    .Replace("\n", "\\n", StringComparison.Ordinal);

                await httpContext.Response.WriteAsync($"data: {normalized}\n\n", cancellationToken);
                await httpContext.Response.Body.FlushAsync(cancellationToken);
            }

            if (workspaceService is not null && request.ConversationId is Guid saveConvId && saveConvId != Guid.Empty && fullReply.Length > 0)
            {
                await workspaceService.AppendExchangeAsync(
                    userId,
                    saveConvId,
                    request.Message,
                    fullReply.ToString(),
                    CancellationToken.None);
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

    private static async Task<IResult> GetConversationsAsync(
        HttpContext httpContext,
        int limit = 20,
        CancellationToken cancellationToken = default)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        ITutorWorkspaceService? workspaceService = httpContext.RequestServices.GetService<ITutorWorkspaceService>();
        if (workspaceService is null)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        IReadOnlyList<TutorConversationSummaryDto> items = await workspaceService
            .GetConversationsAsync(userId, limit, cancellationToken);
        return Results.Ok(items);
    }

    private static async Task<IResult> GetConversationDetailAsync(
        Guid conversationId,
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        ITutorWorkspaceService? workspaceService = httpContext.RequestServices.GetService<ITutorWorkspaceService>();
        if (workspaceService is null)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        TutorConversationDetailDto? conv = await workspaceService
            .GetConversationAsync(userId, conversationId, cancellationToken);
        return conv is null ? Results.NotFound() : Results.Ok(conv);
    }

    private static async Task<IResult> CreateConversationAsync(
        CreateConversationHttpRequest request,
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        ITutorWorkspaceService? workspaceService = httpContext.RequestServices.GetService<ITutorWorkspaceService>();
        if (workspaceService is null)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        TutorConversationDetailDto created = await workspaceService.CreateConversationAsync(
            userId,
            request.Title,
            request.Mode,
            request.SessionId,
            request.QuestionId,
            cancellationToken);
        return Results.Created($"/api/v1/tutor/conversations/{created.Id}", created);
    }

    private static async Task<IResult> DeleteConversationAsync(
        Guid conversationId,
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        ITutorWorkspaceService? workspaceService = httpContext.RequestServices.GetService<ITutorWorkspaceService>();
        if (workspaceService is null)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        bool deleted = await workspaceService.DeleteConversationAsync(userId, conversationId, cancellationToken);
        return deleted ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> GetStudyCardsAsync(
        HttpContext httpContext,
        bool dueOnly = false,
        CancellationToken cancellationToken = default)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        ITutorWorkspaceService? workspaceService = httpContext.RequestServices.GetService<ITutorWorkspaceService>();
        if (workspaceService is null)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        IReadOnlyList<UserStudyCardDto> cards = await workspaceService
            .GetStudyCardsAsync(userId, dueOnly, cancellationToken);
        return Results.Ok(cards);
    }

    private static async Task<IResult> SaveStudyCardAsync(
        SaveStudyCardRequest request,
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        ITutorWorkspaceService? workspaceService = httpContext.RequestServices.GetService<ITutorWorkspaceService>();
        if (workspaceService is null)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        try
        {
            UserStudyCardDto card = await workspaceService.SaveStudyCardAsync(userId, request, cancellationToken);
            return Results.Created($"/api/v1/tutor/study-cards/{card.Id}", card);
        }
        catch (DomainException ex)
        {
            return ProblemResultMapper.ToProblem(
                ex.Error,
                StatusCodes.Status400BadRequest,
                "Invalid Study Card",
                httpContext);
        }
    }

    private static async Task<IResult> ReviewStudyCardAsync(
        Guid cardId,
        ReviewStudyCardHttpRequest request,
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        ITutorWorkspaceService? workspaceService = httpContext.RequestServices.GetService<ITutorWorkspaceService>();
        if (workspaceService is null)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        UserStudyCardDto? updated = await workspaceService.ReviewStudyCardAsync(
            userId,
            cardId,
            request.Remembered,
            cancellationToken);
        return updated is null ? Results.NotFound() : Results.Ok(updated);
    }

    private static async Task<IResult> DeleteStudyCardAsync(
        Guid cardId,
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        ITutorWorkspaceService? workspaceService = httpContext.RequestServices.GetService<ITutorWorkspaceService>();
        if (workspaceService is null)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        bool deleted = await workspaceService.DeleteStudyCardAsync(userId, cardId, cancellationToken);
        return deleted ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> GetReminderAsync(
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        ITutorWorkspaceService? workspaceService = httpContext.RequestServices.GetService<ITutorWorkspaceService>();
        if (workspaceService is null)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        TutorReminderPreferenceDto pref = await workspaceService
            .GetReminderPreferenceAsync(userId, cancellationToken);
        return Results.Ok(pref);
    }

    private static async Task<IResult> UpdateReminderAsync(
        UpdateReminderHttpRequest request,
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        ITutorWorkspaceService? workspaceService = httpContext.RequestServices.GetService<ITutorWorkspaceService>();
        if (workspaceService is null)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        try
        {
            TutorReminderPreferenceDto pref = await workspaceService.UpdateReminderPreferenceAsync(
                userId,
                request.Enabled,
                request.ReminderTimeLocal,
                request.TimeZoneId,
                cancellationToken);
            return Results.Ok(pref);
        }
        catch (DomainException ex)
        {
            return ProblemResultMapper.ToProblem(
                ex.Error,
                StatusCodes.Status400BadRequest,
                "Invalid Reminder Preference",
                httpContext);
        }
    }

    private static async Task<IResult> GetDailyPlanAsync(
        HttpContext httpContext,
        string? level = null,
        CancellationToken cancellationToken = default)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        ITutorWorkspaceService? workspaceService = httpContext.RequestServices.GetService<ITutorWorkspaceService>();
        if (workspaceService is null)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        DailyFiveMinutePlanDto plan = await workspaceService
            .GetDailyFiveMinutePlanAsync(userId, level, cancellationToken);
        return Results.Ok(plan);
    }

    private static async Task<IResult> GetExtraPracticeQuestionAsync(
        ExtraPracticeQuestionHttpRequest request,
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        ITutorWorkspaceService? workspaceService = httpContext.RequestServices.GetService<ITutorWorkspaceService>();
        if (workspaceService is null)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        QuestionPromptContract? question = await workspaceService.GetExtraPracticeQuestionAsync(
            userId,
            request.ContentLevel,
            request.ExcludeQuestionIds,
            cancellationToken);
        return question is null ? Results.NotFound() : Results.Ok(question);
    }

    private static async Task<IResult> SubmitDailyPlanPracticeAsync(
        SubmitDailyPlanPracticeHttpRequest request,
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        if (!httpContext.User.TryGetUserId(out _))
        {
            return Results.Unauthorized();
        }

        ITutorWorkspaceService? workspaceService = httpContext.RequestServices.GetService<ITutorWorkspaceService>();
        if (workspaceService is null)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        QuestionEvaluationContract? eval = await workspaceService.SubmitDailyPlanPracticeAsync(
            request.QuestionId,
            request.SubmittedOptionId,
            cancellationToken);
        return eval is null ? Results.NotFound() : Results.Ok(eval);
    }

    private static async Task<IResult> CompleteDailyPlanAsync(
        HttpContext httpContext,
        CancellationToken cancellationToken = default)
    {
        if (!httpContext.User.TryGetUserId(out Guid userId))
        {
            return Results.Unauthorized();
        }

        ITutorWorkspaceService? workspaceService = httpContext.RequestServices.GetService<ITutorWorkspaceService>();
        if (workspaceService is null)
        {
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        DailyFiveMinuteCompleteResultDto result = await workspaceService
            .CompleteDailyPlanAsync(userId, cancellationToken);

        if (result.NewlyCompletedToday && result.AwardedXp > 0)
        {
            IGamificationXpGateway? xpGateway = httpContext.RequestServices.GetService<IGamificationXpGateway>();
            if (xpGateway is not null)
            {
                await xpGateway.AwardXpAndTouchStreakAsync(userId, result.AwardedXp, cancellationToken);
            }
        }

        return Results.Ok(result);
    }

    private sealed record TutorChatTurnHttpDto(string Role, string Content);

    private sealed record TutorChatHttpRequest(
        Guid SessionId,
        Guid QuestionId,
        string Message,
        IReadOnlyList<TutorChatTurnHttpDto>? History = null,
        Guid? ConversationId = null);

    private sealed record CreateConversationHttpRequest(
        string? Title = null,
        string? Mode = "General",
        Guid? SessionId = null,
        Guid? QuestionId = null);

    private sealed record ReviewStudyCardHttpRequest(bool Remembered);

    private sealed record UpdateReminderHttpRequest(
        bool Enabled,
        string ReminderTimeLocal,
        string? TimeZoneId = "Asia/Ho_Chi_Minh");

    private sealed record ExtraPracticeQuestionHttpRequest(
        string? ContentLevel = null,
        IReadOnlyCollection<Guid>? ExcludeQuestionIds = null);

    private sealed record SubmitDailyPlanPracticeHttpRequest(
        Guid QuestionId,
        Guid SubmittedOptionId);
}
