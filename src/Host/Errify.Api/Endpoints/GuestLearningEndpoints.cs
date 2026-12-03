using Errify.Api.Infrastructure;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Results;

namespace Errify.Api.Endpoints;

internal static class GuestLearningEndpoints
{
    public const string GuestPracticeRateLimitPolicy = "guest-practice";
    public const string GuestIdHeaderName = "X-Errify-Guest-Id";
    private const string VisitorCookieName = "errify_vid";

    private static readonly Error PracticeLimitReachedError = new(
        "Guest.PracticeLimitReached",
        "Bạn đã hoàn thành 3 lượt luyện tập miễn phí. Vui lòng đăng nhập hoặc đăng ký tài khoản để tiếp tục luyện tập không giới hạn.");

    private static readonly Error QuestionBankUnavailableError = new(
        "Guest.QuestionBankUnavailable",
        "Ngân hàng câu hỏi hiện chưa sẵn sàng.");

    private static readonly Error InvalidAnswerOptionError = new(
        "Guest.InvalidAnswerOption",
        "Không tìm thấy câu hỏi hoặc phương án trả lời hợp lệ.");

    public static RouteGroupBuilder MapGuestLearningEndpoints(this IEndpointRouteBuilder endpoints)
    {
        RouteGroupBuilder group = endpoints.MapGroup("/api/v1/learning/guest")
            .WithTags("Guest Learning")
            .AllowAnonymous()
            .RequireRateLimiting(GuestPracticeRateLimitPolicy);

        group.MapGet("/quota", GetQuotaAsync);
        group.MapPost("/questions", GetGuestQuestionsAsync);
        group.MapPost("/evaluate", EvaluateGuestAnswerAsync);

        return group;
    }

    private static Task<IResult> GetQuotaAsync(
        IGuestPracticeQuotaStore quotaStore,
        HttpContext httpContext)
    {
        string guestKey = ResolveGuestKey(httpContext);
        GuestQuotaStatus status = quotaStore.GetStatus(guestKey);
        return Task.FromResult(Results.Ok(status));
    }

    private static async Task<IResult> GetGuestQuestionsAsync(
        GuestQuestionsHttpRequest request,
        IGuestPracticeQuotaStore quotaStore,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        string guestKey = ResolveGuestKey(httpContext);
        GuestQuotaStatus status = quotaStore.GetStatus(guestKey);

        if (status.IsLimitReached)
        {
            return ProblemResultMapper.ToProblem(
                PracticeLimitReachedError,
                StatusCodes.Status403Forbidden,
                "Guest Practice Limit Reached",
                httpContext);
        }

        IQuestionBankGateway? questionBank = httpContext.RequestServices.GetService<IQuestionBankGateway>();
        if (questionBank is null)
        {
            return ProblemResultMapper.ToProblem(
                QuestionBankUnavailableError,
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                httpContext);
        }

        int desiredCount = Math.Clamp(request.QuestionCount, 1, status.RemainingAttempts);
        IReadOnlyList<QuestionPromptContract> prompts = !string.IsNullOrWhiteSpace(request.ErrorPatternCode)
            ? await questionBank.GetRandomQuestionsByPatternAsync(
                request.ErrorPatternCode.Trim().ToUpperInvariant(),
                desiredCount,
                cancellationToken: cancellationToken)
            : await questionBank.GetRandomQuestionsAsync(
                desiredCount,
                request.ContentLevel,
                cancellationToken);

        return Results.Ok(new GuestPracticeQuestionsResponse(prompts, status));
    }

    private static async Task<IResult> EvaluateGuestAnswerAsync(
        GuestEvaluateHttpRequest request,
        IGuestPracticeQuotaStore quotaStore,
        HttpContext httpContext,
        CancellationToken cancellationToken)
    {
        string guestKey = ResolveGuestKey(httpContext);
        GuestQuotaStatus preStatus = quotaStore.GetStatus(guestKey);
        if (preStatus.IsLimitReached)
        {
            return ProblemResultMapper.ToProblem(
                PracticeLimitReachedError,
                StatusCodes.Status403Forbidden,
                "Guest Practice Limit Reached",
                httpContext);
        }

        IQuestionBankGateway? questionBank = httpContext.RequestServices.GetService<IQuestionBankGateway>();
        if (questionBank is null)
        {
            return ProblemResultMapper.ToProblem(
                QuestionBankUnavailableError,
                StatusCodes.Status503ServiceUnavailable,
                "Service Unavailable",
                httpContext);
        }

        QuestionEvaluationContract? evaluation = await questionBank
            .EvaluateAnswerAsync(request.QuestionId, request.AnswerOptionId, cancellationToken);

        if (evaluation is null)
        {
            return ProblemResultMapper.ToProblem(
                InvalidAnswerOptionError,
                StatusCodes.Status400BadRequest,
                "Invalid Guest Answer",
                httpContext);
        }

        (bool allowed, GuestQuotaStatus afterStatus) = quotaStore.TryConsume(guestKey);
        if (!allowed)
        {
            return ProblemResultMapper.ToProblem(
                PracticeLimitReachedError,
                StatusCodes.Status403Forbidden,
                "Guest Practice Limit Reached",
                httpContext);
        }

        return Results.Ok(new GuestEvaluateResponse(
            request.QuestionId,
            request.AnswerOptionId,
            evaluation.IsCorrect,
            evaluation.ExplanationVi,
            afterStatus.UsedAttempts,
            afterStatus.MaxAttempts,
            afterStatus.RemainingAttempts,
            afterStatus.IsLimitReached,
            evaluation.CorrectAnswerOptionId));
    }

    private static string ResolveGuestKey(HttpContext httpContext)
    {
        if (httpContext.Request.Headers.TryGetValue(GuestIdHeaderName, out var headerValues))
        {
            string? headerId = headerValues.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(headerId) && headerId.Length <= 128)
            {
                return $"gid:{headerId.Trim()}";
            }
        }

        if (httpContext.Request.Cookies.TryGetValue(VisitorCookieName, out string? cookieId) &&
            !string.IsNullOrWhiteSpace(cookieId) &&
            cookieId.Length <= 128)
        {
            return $"vid:{cookieId.Trim()}";
        }

        string ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return $"ip:{ip}";
    }

    private sealed record GuestQuestionsHttpRequest(
        int QuestionCount = 3,
        string? ContentLevel = null,
        string? ErrorPatternCode = null);

    private sealed record GuestEvaluateHttpRequest(
        Guid QuestionId,
        Guid AnswerOptionId);

    public sealed record GuestPracticeQuestionsResponse(
        IReadOnlyList<QuestionPromptContract> Questions,
        GuestQuotaStatus Quota);

    public sealed record GuestEvaluateResponse(
        Guid QuestionId,
        Guid SubmittedAnswerOptionId,
        bool IsCorrect,
        string ExplanationVi,
        int UsedAttempts,
        int MaxAttempts,
        int RemainingAttempts,
        bool RequiresLoginAfterThis,
        Guid? CorrectAnswerOptionId = null);
}
