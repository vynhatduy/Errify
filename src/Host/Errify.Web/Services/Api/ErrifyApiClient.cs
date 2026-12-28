using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using Errify.Web.Models;

namespace Errify.Web.Services.Api;

public sealed class ErrifyApiClient : IErrifyApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;

    public ErrifyApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public Task<ApiResult<AuthUserResponse>> RegisterAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, AuthUserResponse>(
            "/api/v1/auth/register",
            new { Email = email, Password = password },
            cancellationToken);
    }

    public Task<ApiResult<AuthUserResponse>> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, AuthUserResponse>(
            "/api/v1/auth/login",
            new { Email = email, Password = password },
            cancellationToken);
    }

    public Task<ApiResult<AuthUserResponse>> RefreshAsync(CancellationToken cancellationToken = default)
    {
        return PostEmptyAsync<AuthUserResponse>("/api/v1/auth/refresh", cancellationToken);
    }

    public async Task<ApiResult> LogoutAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .PostAsync("/api/v1/auth/logout", content: null, cancellationToken)
                .ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                return ApiResult.Success((int)response.StatusCode);
            }

            ApiProblemDetails problem = await ParseProblemAsync(response, cancellationToken).ConfigureAwait(false);
            return ApiResult.Failure((int)response.StatusCode, problem);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult.Failure(503, CreateConnectionProblem(ex));
        }
    }

    public Task<ApiResult<AuthUserResponse>> GetAuthMeAsync(CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<AuthUserResponse>("/api/v1/auth/me", cancellationToken);
    }

    public Task<ApiResult> VerifyEmailAsync(string email, string token, CancellationToken cancellationToken = default)
    {
        return PostJsonNoContentAsync("/api/v1/auth/verify-email", new { Email = email, Token = token }, cancellationToken);
    }

    public Task<ApiResult> ResendEmailOtpAsync(string? email = null, CancellationToken cancellationToken = default)
    {
        return PostJsonNoContentAsync("/api/v1/auth/resend-otp", new { Email = email }, cancellationToken);
    }

    public Task<ApiResult> ForgotPasswordAsync(
        string email,
        string? resetBaseUrl = null,
        CancellationToken cancellationToken = default)
    {
        return PostJsonNoContentAsync(
            "/api/v1/auth/forgot-password",
            new { Email = email, ResetBaseUrl = resetBaseUrl },
            cancellationToken);
    }

    public Task<ApiResult> ValidateResetPasswordTokenAsync(string token, CancellationToken cancellationToken = default)
    {
        string encoded = Uri.EscapeDataString(token);
        return GetNoContentAsync($"/api/v1/auth/reset-password/validate?token={encoded}", cancellationToken);
    }

    public Task<ApiResult> ResetPasswordAsync(
        string token,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        return PostJsonNoContentAsync(
            "/api/v1/auth/reset-password",
            new { Token = token, NewPassword = newPassword },
            cancellationToken);
    }

    public Task<ApiResult<VerificationPolicyViewModel>> GetVerificationPolicyAsync(CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<VerificationPolicyViewModel>("/api/v1/auth/verification-policy", cancellationToken);
    }

    public Task<ApiResult<AdminAuthSettingsViewModel>> GetAdminAuthSettingsAsync(CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<AdminAuthSettingsViewModel>("/api/v1/admin/auth-settings", cancellationToken);
    }

    public Task<ApiResult<AdminAuthSettingsViewModel>> UpdateAdminAuthSettingsAsync(
        UpdateAdminAuthSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        return PutJsonAsync<UpdateAdminAuthSettingsRequest, AdminAuthSettingsViewModel>(
            "/api/v1/admin/auth-settings",
            request,
            cancellationToken);
    }

    public Task<ApiResult> TestAdminSmtpEmailAsync(string targetEmail, CancellationToken cancellationToken = default)
    {
        return PostJsonNoContentAsync("/api/v1/admin/auth-settings/test-email", new { TargetEmail = targetEmail }, cancellationToken);
    }

    public Task<ApiResult<UserAccountInfoViewModel>> GetAccountInfoAsync(CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<UserAccountInfoViewModel>("/api/v1/auth/account", cancellationToken);
    }

    public Task<ApiResult<UserAccountInfoViewModel>> UpdateAccountInfoAsync(
        UpdateAccountInfoRequest request,
        CancellationToken cancellationToken = default)
    {
        return PatchJsonAsync<UpdateAccountInfoRequest, UserAccountInfoViewModel>(
            "/api/v1/auth/account",
            request,
            cancellationToken);
    }

    public async Task<ApiResult> ChangePasswordAsync(
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .PostAsJsonAsync("/api/v1/auth/change-password", request, JsonOptions, cancellationToken)
                .ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                return ApiResult.Success((int)response.StatusCode);
            }

            ApiProblemDetails problem = await ParseProblemAsync(response, cancellationToken).ConfigureAwait(false);
            return ApiResult.Failure((int)response.StatusCode, problem);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult.Failure(503, CreateConnectionProblem(ex));
        }
    }

    public Task<ApiResult<UserProfileViewModel>> GetMeAsync(CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<UserProfileViewModel>("/api/v1/users/me", cancellationToken);
    }

    public async Task<ApiResult<UserDataExportViewModel>> ExportMyDataAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .GetAsync("/api/v1/users/me/export", cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                ApiProblemDetails problem = await ParseProblemAsync(response, cancellationToken).ConfigureAwait(false);
                return ApiResult<UserDataExportViewModel>.Failure((int)response.StatusCode, problem);
            }

            string content = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            string? fileName = response.Content.Headers.ContentDisposition?.FileNameStar
                ?? response.Content.Headers.ContentDisposition?.FileName;
            if (!string.IsNullOrWhiteSpace(fileName))
            {
                fileName = fileName.Trim('"');
            }
            else
            {
                fileName = "errify-data-export.json";
            }

            return ApiResult<UserDataExportViewModel>.Success(
                new UserDataExportViewModel(fileName, content),
                (int)response.StatusCode);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult<UserDataExportViewModel>.Failure(503, CreateConnectionProblem(ex));
        }
    }

    public Task<ApiResult<UserProfileViewModel>> UpdateMySettingsAsync(
        UpdateUserSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        return PatchJsonAsync<UpdateUserSettingsRequest, UserProfileViewModel>(
            "/api/v1/users/me/settings",
            request,
            cancellationToken);
    }

    public Task<ApiResult<UserProfileViewModel>> UpdateMyPrivacyAsync(
        UpdateUserPrivacyRequest request,
        CancellationToken cancellationToken = default)
    {
        return PatchJsonAsync<UpdateUserPrivacyRequest, UserProfileViewModel>(
            "/api/v1/users/me/privacy",
            request,
            cancellationToken);
    }

    public Task<ApiResult<IReadOnlyList<UserDirectoryItemViewModel>>> SearchUsersAsync(
        string query,
        int take = 8,
        CancellationToken cancellationToken = default)
    {
        string encoded = Uri.EscapeDataString((query ?? string.Empty).Trim());
        int clampedTake = Math.Clamp(take, 1, 20);
        return GetJsonAsync<IReadOnlyList<UserDirectoryItemViewModel>>(
            $"/api/v1/users/search?q={encoded}&take={clampedTake}",
            cancellationToken);
    }

    public Task<ApiResult<PublicUserProfileViewModel>> GetPublicUserProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<PublicUserProfileViewModel>($"/api/v1/users/{userId}", cancellationToken);
    }

    public Task<ApiResult<GamificationProfileViewModel>> GetGamificationProfileAsync(CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<GamificationProfileViewModel>("/api/v1/gamification/me", cancellationToken);
    }

    public Task<ApiResult<MyCardsCollectionViewModel>> GetMyCardsAsync(CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<MyCardsCollectionViewModel>("/api/v1/gamification/me/cards", cancellationToken);
    }

    public Task<ApiResult<MyCardsCollectionViewModel>> GetCardsCatalogOrCollectionAsync(CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<MyCardsCollectionViewModel>("/api/v1/gamification/cards", cancellationToken);
    }

    public Task<ApiResult<CardDetailViewModel>> GetCardDetailAsync(Guid cardId, CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<CardDetailViewModel>($"/api/v1/gamification/cards/{cardId}", cancellationToken);
    }

    public Task<ApiResult<CardDetailViewModel>> ReviewUserCardAsync(
        Guid cardId,
        bool remembered,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, CardDetailViewModel>(
            $"/api/v1/gamification/me/cards/{cardId}/review",
            new { Remembered = remembered },
            cancellationToken);
    }

    public Task<ApiResult<IReadOnlyList<UserErrorSummaryViewModel>>> GetMyErrorAnalysisAsync(CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<IReadOnlyList<UserErrorSummaryViewModel>>("/api/v1/error-analysis/me", cancellationToken);
    }

    public Task<ApiResult<LearningSessionViewModel>> StartSessionAsync(
        int questionCount = 5,
        string? contentLevel = null,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, LearningSessionViewModel>(
            "/api/v1/learning/sessions",
            new { QuestionCount = questionCount, ContentLevel = contentLevel },
            cancellationToken);
    }

    public Task<ApiResult<LearningSessionViewModel>> StartCardPracticeSessionAsync(
        Guid cardId,
        string errorPatternCode,
        int questionCount = 5,
        string? contentLevel = null,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, LearningSessionViewModel>(
            "/api/v1/learning/sessions",
            new
            {
                QuestionCount = questionCount,
                ContentLevel = string.IsNullOrWhiteSpace(contentLevel) ? null : contentLevel,
                ErrorPatternCode = errorPatternCode,
                Mode = (int)LearningSessionModeView.CardPractice,
                SourceCardId = cardId
            },
            cancellationToken);
    }

    public Task<ApiResult<GuestQuotaViewModel>> GetGuestQuotaAsync(CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<GuestQuotaViewModel>("/api/v1/learning/guest/quota", cancellationToken);
    }

    public Task<ApiResult<GuestPracticeQuestionsViewModel>> GetGuestQuestionsAsync(
        int questionCount = 3,
        string? contentLevel = null,
        string? errorPatternCode = null,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, GuestPracticeQuestionsViewModel>(
            "/api/v1/learning/guest/questions",
            new
            {
                QuestionCount = questionCount,
                ContentLevel = contentLevel,
                ErrorPatternCode = errorPatternCode
            },
            cancellationToken);
    }

    public Task<ApiResult<GuestEvaluateResultViewModel>> EvaluateGuestAnswerAsync(
        Guid questionId,
        Guid answerOptionId,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, GuestEvaluateResultViewModel>(
            "/api/v1/learning/guest/evaluate",
            new
            {
                QuestionId = questionId,
                AnswerOptionId = answerOptionId
            },
            cancellationToken);
    }

    public Task<ApiResult<LearningSessionViewModel>> GetSessionAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<LearningSessionViewModel>($"/api/v1/learning/sessions/{sessionId}", cancellationToken);
    }

    public Task<ApiResult<TodayPracticeSummaryViewModel>> GetTodayPracticeSummaryAsync(
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<TodayPracticeSummaryViewModel>("/api/v1/learning/sessions/today-summary", cancellationToken);
    }

    public Task<ApiResult<SubmitAnswerResultViewModel>> SubmitAnswerAsync(
        Guid sessionId,
        Guid questionId,
        Guid answerOptionId,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, SubmitAnswerResultViewModel>(
            $"/api/v1/learning/sessions/{sessionId}/questions/{questionId}/submit",
            new { AnswerOptionId = answerOptionId },
            cancellationToken);
    }

    public Task<ApiResult<ReflexSessionViewModel>> StartReflexSessionAsync(
        int clusterCount = 3,
        int questionsPerCluster = 3,
        string? contentLevel = null,
        CancellationToken cancellationToken = default)
        => StartReflexSessionAsync(
            clusterCount,
            questionsPerCluster,
            contentLevel,
            questionCount: null,
            tenseGroup: null,
            cancellationToken);

    public Task<ApiResult<ReflexSessionViewModel>> StartReflexSessionAsync(
        int clusterCount,
        int questionsPerCluster,
        string? contentLevel,
        int? questionCount,
        string? tenseGroup,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, ReflexSessionViewModel>(
            "/api/v1/learning/reflex-sessions",
            new
            {
                ClusterCount = clusterCount,
                QuestionsPerCluster = questionsPerCluster,
                ContentLevel = contentLevel,
                QuestionCount = questionCount,
                TenseGroup = tenseGroup
            },
            cancellationToken);
    }

    public Task<ApiResult<ReflexSessionViewModel>> GetReflexSessionAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<ReflexSessionViewModel>($"/api/v1/learning/reflex-sessions/{sessionId}", cancellationToken);
    }

    public Task<ApiResult<ReflexAttemptResultViewModel>> SubmitReflexAttemptAsync(
        Guid sessionId,
        Guid questionId,
        string? submittedText,
        Guid? submittedOptionId = null,
        CancellationToken cancellationToken = default,
        int? responseTimeMs = null)
    {
        return PostJsonAsync<object, ReflexAttemptResultViewModel>(
            $"/api/v1/learning/reflex-sessions/{sessionId}/attempt",
            new { QuestionId = questionId, SubmittedText = submittedText, SubmittedOptionId = submittedOptionId, ResponseTimeMs = responseTimeMs },
            cancellationToken);
    }

    public Task<ApiResult<AdminReflexQuestionPageViewModel>> GetAdminReflexQuestionsAsync(
        string? signalTag = null,
        string? tenseGroup = null,
        string? search = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var queryParams = new List<string> { $"page={page}", $"pageSize={pageSize}" };
        if (!string.IsNullOrWhiteSpace(signalTag))
        {
            queryParams.Add($"signalTag={Uri.EscapeDataString(signalTag.Trim())}");
        }

        if (!string.IsNullOrWhiteSpace(tenseGroup))
        {
            queryParams.Add($"tenseGroup={Uri.EscapeDataString(tenseGroup.Trim())}");
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            queryParams.Add($"search={Uri.EscapeDataString(search.Trim())}");
        }

        string url = "/api/v1/admin/reflex-questions?" + string.Join("&", queryParams);
        return GetJsonAsync<AdminReflexQuestionPageViewModel>(url, cancellationToken);
    }

    public Task<ApiResult<AdminReflexQuestionViewModel>> CreateAdminReflexQuestionAsync(
        UpsertAdminReflexQuestionRequest request,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<UpsertAdminReflexQuestionRequest, AdminReflexQuestionViewModel>(
            "/api/v1/admin/reflex-questions",
            request,
            cancellationToken);
    }

    public Task<ApiResult<AdminReflexQuestionViewModel>> UpdateAdminReflexQuestionAsync(
        Guid id,
        UpsertAdminReflexQuestionRequest request,
        CancellationToken cancellationToken = default)
    {
        return PutJsonAsync<UpsertAdminReflexQuestionRequest, AdminReflexQuestionViewModel>(
            $"/api/v1/admin/reflex-questions/{id}",
            request,
            cancellationToken);
    }

    public Task<ApiResult> DeleteAdminReflexQuestionAsync(
        Guid id,
        CancellationToken cancellationToken = default)
    {
        return DeleteEmptyAsync($"/api/v1/admin/reflex-questions/{id}", cancellationToken);
    }

    public async Task<ApiResult<ImportReflexQuestionsResultViewModel>> ImportAdminReflexQuestionsAsync(
        string rawJson,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var content = new StringContent(rawJson ?? string.Empty, System.Text.Encoding.UTF8, "application/json");
            using HttpResponseMessage response = await _httpClient
                .PostAsync("/api/v1/admin/reflex-questions/import", content, cancellationToken)
                .ConfigureAwait(false);

            return await ReadResultAsync<ImportReflexQuestionsResultViewModel>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult<ImportReflexQuestionsResultViewModel>.Failure(503, CreateConnectionProblem(ex));
        }
    }

    public Task<ApiResult<DailyReviewQueueViewModel>> GetTodayDailyReviewAsync(CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<DailyReviewQueueViewModel>("/api/v1/adaptive-learning/daily-reviews/today", cancellationToken);
    }

    public Task<ApiResult<DailyReviewQueueViewModel>> GenerateDailyReviewAsync(
        int targetQuestionCount = 12,
        CancellationToken cancellationToken = default) =>
        GenerateDailyReviewAsync(targetQuestionCount, contentLevel: null, forceRegenerate: false, cancellationToken);

    public Task<ApiResult<DailyReviewQueueViewModel>> GenerateDailyReviewAsync(
        int targetQuestionCount,
        string? contentLevel,
        bool forceRegenerate = false,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, DailyReviewQueueViewModel>(
            "/api/v1/adaptive-learning/daily-reviews/generate",
            new
            {
                TargetQuestionCount = targetQuestionCount,
                ContentLevel = contentLevel,
                ForceRegenerate = forceRegenerate
            },
            cancellationToken);
    }

    public Task<ApiResult<SubmitDailyReviewAnswerViewModel>> SubmitDailyReviewAnswerAsync(
        Guid queueId,
        Guid itemId,
        Guid submittedOptionId,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, SubmitDailyReviewAnswerViewModel>(
            $"/api/v1/adaptive-learning/daily-reviews/{queueId}/items/{itemId}/submit",
            new { SubmittedOptionId = submittedOptionId },
            cancellationToken);
    }

    public IAsyncEnumerable<string> StreamTutorChatAsync(
        Guid sessionId,
        Guid questionId,
        string message,
        CancellationToken cancellationToken = default) =>
        StreamTutorChatAsync(sessionId, questionId, message, history: null, cancellationToken);

    public IAsyncEnumerable<string> StreamTutorChatAsync(
        Guid sessionId,
        Guid questionId,
        string message,
        IReadOnlyList<TutorChatTurnViewModel>? history,
        CancellationToken cancellationToken = default) =>
        StreamTutorChatAsync(sessionId, questionId, message, history, conversationId: null, cancellationToken);

    public async IAsyncEnumerable<string> StreamTutorChatAsync(
        Guid sessionId,
        Guid questionId,
        string message,
        IReadOnlyList<TutorChatTurnViewModel>? history,
        Guid? conversationId,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/tutor/chat");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        request.Content = JsonContent.Create(
            new
            {
                SessionId = sessionId,
                QuestionId = questionId,
                Message = message,
                History = history,
                ConversationId = conversationId
            },
            options: JsonOptions);

        using HttpResponseMessage response = await _httpClient
            .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            ApiProblemDetails problem = await ParseProblemAsync(response, cancellationToken).ConfigureAwait(false);
            throw new HttpRequestException(
                problem.Detail ?? problem.Title ?? "Không thể kết nối gia sư AI.",
                inner: null,
                statusCode: response.StatusCode);
        }

        await using Stream stream = await response.Content
            .ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);
        using var reader = new StreamReader(stream);

        string? currentEvent = null;
        while (!reader.EndOfStream && !cancellationToken.IsCancellationRequested)
        {
            string? line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                break;
            }

            if (string.IsNullOrWhiteSpace(line))
            {
                currentEvent = null;
                continue;
            }

            if (line.StartsWith(':'))
            {
                continue;
            }

            if (line.StartsWith("event:", StringComparison.OrdinalIgnoreCase))
            {
                currentEvent = line["event:".Length..].Trim();
                continue;
            }

            if (!line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string rawPayload = line["data:".Length..];
            if (rawPayload.StartsWith(' '))
            {
                rawPayload = rawPayload[1..];
            }

            if (string.Equals(currentEvent, "error", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    string.IsNullOrWhiteSpace(rawPayload)
                        ? "Luồng phản hồi từ Gia sư AI tạm thời bị gián đoạn. Vui lòng thử lại."
                        : rawPayload.Trim());
            }

            if (string.Equals(rawPayload.Trim(), "[DONE]", StringComparison.Ordinal))
            {
                yield break;
            }

            if (rawPayload.Length > 0)
            {
                yield return rawPayload.Replace("\\n", "\n", StringComparison.Ordinal);
            }
        }
    }

    public Task<ApiResult<IReadOnlyList<TutorConversationSummaryViewModel>>> GetTutorConversationsAsync(
        CancellationToken cancellationToken = default) =>
        GetJsonAsync<IReadOnlyList<TutorConversationSummaryViewModel>>("/api/v1/tutor/conversations", cancellationToken);

    public Task<ApiResult<TutorConversationDetailViewModel>> GetTutorConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default) =>
        GetJsonAsync<TutorConversationDetailViewModel>($"/api/v1/tutor/conversations/{conversationId}", cancellationToken);

    public Task<ApiResult<TutorConversationDetailViewModel>> CreateTutorConversationAsync(
        string? title = null,
        string? mode = "General",
        Guid? sessionId = null,
        Guid? questionId = null,
        CancellationToken cancellationToken = default) =>
        PostJsonAsync<object, TutorConversationDetailViewModel>(
            "/api/v1/tutor/conversations",
            new { Title = title, Mode = mode, SessionId = sessionId, QuestionId = questionId },
            cancellationToken);

    public Task<ApiResult> DeleteTutorConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default) =>
        DeleteEmptyAsync($"/api/v1/tutor/conversations/{conversationId}", cancellationToken);

    public Task<ApiResult<IReadOnlyList<UserStudyCardViewModel>>> GetStudyCardsAsync(
        bool dueOnly = false,
        CancellationToken cancellationToken = default) =>
        GetJsonAsync<IReadOnlyList<UserStudyCardViewModel>>(
            dueOnly ? "/api/v1/tutor/study-cards?dueOnly=true" : "/api/v1/tutor/study-cards",
            cancellationToken);

    public Task<ApiResult<UserStudyCardViewModel>> SaveStudyCardAsync(
        string title,
        string frontContent,
        string backExplanation,
        string? exampleSentence = null,
        string? errorPatternCode = null,
        Guid? sourceConversationId = null,
        CancellationToken cancellationToken = default) =>
        PostJsonAsync<object, UserStudyCardViewModel>(
            "/api/v1/tutor/study-cards",
            new
            {
                Title = title,
                FrontContent = frontContent,
                BackExplanation = backExplanation,
                ExampleSentence = exampleSentence,
                ErrorPatternCode = errorPatternCode,
                SourceConversationId = sourceConversationId
            },
            cancellationToken);

    public Task<ApiResult<UserStudyCardViewModel>> ReviewStudyCardAsync(
        Guid cardId,
        bool remembered,
        CancellationToken cancellationToken = default) =>
        PostJsonAsync<object, UserStudyCardViewModel>(
            $"/api/v1/tutor/study-cards/{cardId}/review",
            new { Remembered = remembered },
            cancellationToken);

    public Task<ApiResult> DeleteStudyCardAsync(
        Guid cardId,
        CancellationToken cancellationToken = default) =>
        DeleteEmptyAsync($"/api/v1/tutor/study-cards/{cardId}", cancellationToken);

    public Task<ApiResult<DailyFiveMinutePlanViewModel>> GetDailyFiveMinutePlanAsync(
        string? level = null,
        CancellationToken cancellationToken = default)
    {
        string url = string.IsNullOrWhiteSpace(level)
            ? "/api/v1/tutor/daily-plan/today"
            : $"/api/v1/tutor/daily-plan/today?level={Uri.EscapeDataString(level.Trim())}";
        return GetJsonAsync<DailyFiveMinutePlanViewModel>(url, cancellationToken);
    }

    public Task<ApiResult<DailyPlanQuestionViewModel>> GetExtraDailyPlanQuestionAsync(
        string? contentLevel = null,
        IReadOnlyCollection<Guid>? excludeQuestionIds = null,
        CancellationToken cancellationToken = default) =>
        PostJsonAsync<object, DailyPlanQuestionViewModel>(
            "/api/v1/tutor/daily-plan/extra-question",
            new { ContentLevel = contentLevel, ExcludeQuestionIds = excludeQuestionIds },
            cancellationToken);

    public Task<ApiResult<DailyPlanPracticeEvaluationViewModel>> SubmitDailyPlanPracticeAsync(
        Guid questionId,
        Guid submittedOptionId,
        CancellationToken cancellationToken = default) =>
        PostJsonAsync<object, DailyPlanPracticeEvaluationViewModel>(
            "/api/v1/tutor/daily-plan/submit-practice",
            new { QuestionId = questionId, SubmittedOptionId = submittedOptionId },
            cancellationToken);

    public Task<ApiResult<DailyFiveMinuteCompleteResultViewModel>> CompleteDailyFiveMinutePlanAsync(
        CancellationToken cancellationToken = default) =>
        PostJsonAsync<object, DailyFiveMinuteCompleteResultViewModel>(
            "/api/v1/tutor/daily-plan/complete",
            new { },
            cancellationToken);

    public Task<ApiResult<TutorReminderPreferenceViewModel>> UpdateTutorReminderAsync(
        bool enabled,
        string reminderTimeLocal,
        string? timeZoneId = "Asia/Ho_Chi_Minh",
        CancellationToken cancellationToken = default) =>
        PutJsonAsync<object, TutorReminderPreferenceViewModel>(
            "/api/v1/tutor/reminder",
            new { Enabled = enabled, ReminderTimeLocal = reminderTimeLocal, TimeZoneId = timeZoneId },
            cancellationToken);

    public async Task<ApiResult<TranscribedSpeechViewModel>> TranscribeSpeechAsync(
        byte[] audioBytes,
        string fileName,
        string contentType,
        string language = "en",
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var multipart = new MultipartFormDataContent();
            using var fileContent = new ByteArrayContent(audioBytes);
            string baseContentType = string.IsNullOrWhiteSpace(contentType)
                ? "audio/webm"
                : contentType.Split(';', 2, StringSplitOptions.TrimEntries)[0];

            fileContent.Headers.ContentType = new MediaTypeHeaderValue(baseContentType);
            multipart.Add(fileContent, "file", string.IsNullOrWhiteSpace(fileName) ? "recording.webm" : fileName);
            multipart.Add(new StringContent(string.IsNullOrWhiteSpace(language) ? "en" : language), "language");

            using HttpResponseMessage response = await _httpClient
                .PostAsync("/api/v1/audio/stt", multipart, cancellationToken)
                .ConfigureAwait(false);

            return await ReadResultAsync<TranscribedSpeechViewModel>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult<TranscribedSpeechViewModel>.Failure(503, CreateConnectionProblem(ex));
        }
    }

    public Task<ApiResult<IReadOnlyList<NotificationViewModel>>> GetNotificationsAsync(
        int limit = 50,
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<IReadOnlyList<NotificationViewModel>>(
            $"/api/v1/notifications?limit={limit}",
            cancellationToken);
    }

    public async Task<ApiResult<NotificationViewModel>> MarkNotificationAsReadAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Patch,
                $"/api/v1/notifications/{notificationId}/read");

            using HttpResponseMessage response = await _httpClient
                .SendAsync(request, cancellationToken)
                .ConfigureAwait(false);

            return await ReadResultAsync<NotificationViewModel>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult<NotificationViewModel>.Failure(503, CreateConnectionProblem(ex));
        }
    }

    public Task<ApiResult<AdminAiSettingsViewModel>> GetAdminAiSettingsAsync(CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<AdminAiSettingsViewModel>("/api/v1/admin/ai-settings", cancellationToken);
    }

    public Task<ApiResult<AdminAiSettingsViewModel>> UpdateAdminAiSettingsAsync(
        UpdateAdminAiSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        return PutJsonAsync<UpdateAdminAiSettingsRequest, AdminAiSettingsViewModel>(
            "/api/v1/admin/ai-settings",
            request,
            cancellationToken);
    }

    public Task<ApiResult<AiConnectionTestResultViewModel>> TestAdminAiConnectionAsync(
        string? provider,
        string? baseUrl,
        string? apiKey,
        string? model,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, AiConnectionTestResultViewModel>(
            "/api/v1/admin/ai-settings/test",
            new { Provider = provider, BaseUrl = baseUrl, ApiKey = apiKey, Model = model },
            cancellationToken);
    }

    public Task<ApiResult<AiTtsTestResultViewModel>> TestAdminAiTtsAsync(
        string text,
        string? voice,
        bool? useRealAi,
        string? provider,
        string? baseUrl,
        string? apiKey,
        string? ttsModel,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, AiTtsTestResultViewModel>(
            "/api/v1/admin/ai-settings/test-tts",
            new
            {
                Text = text,
                Voice = voice,
                UseRealAi = useRealAi,
                Provider = provider,
                BaseUrl = baseUrl,
                ApiKey = apiKey,
                TtsModel = ttsModel
            },
            cancellationToken);
    }

    public Task<ApiResult<AiProviderModelsResultViewModel>> ListAdminAiModelsAsync(
        string? provider,
        string? baseUrl,
        string? apiKey,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, AiProviderModelsResultViewModel>(
            "/api/v1/admin/ai-settings/models",
            new { Provider = provider, BaseUrl = baseUrl, ApiKey = apiKey },
            cancellationToken);
    }

    public Task<ApiResult<AiPlaygroundResultViewModel>> RunAdminAiPlaygroundAsync(
        string prompt,
        string? systemPrompt,
        string? provider,
        string? baseUrl,
        string? apiKey,
        string? model,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, AiPlaygroundResultViewModel>(
            "/api/v1/admin/ai-settings/playground",
            new
            {
                Prompt = prompt,
                SystemPrompt = systemPrompt,
                Provider = provider,
                BaseUrl = baseUrl,
                ApiKey = apiKey,
                Model = model
            },
            cancellationToken);
    }

    public Task<ApiResult<IReadOnlyList<AdminQuestionViewModel>>> ListAdminQuestionsAsync(
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<IReadOnlyList<AdminQuestionViewModel>>(
            $"/api/v1/admin/questions?skip={skip}&take={take}",
            cancellationToken);
    }

    public Task<ApiResult<AdminQuestionsPageViewModel>> SearchAdminQuestionsAsync(
        string? search = null,
        int? level = null,
        int? source = null,
        string? errorPattern = null,
        string? sortBy = "updatedAt",
        string? sortDir = "desc",
        int skip = 0,
        int take = 20,
        int? approvalStatus = null,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>
        {
            $"skip={Math.Max(0, skip)}",
            $"take={Math.Clamp(take, 1, 100)}"
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");
        }

        if (level.HasValue)
        {
            query.Add($"level={level.Value}");
        }

        if (source.HasValue)
        {
            query.Add($"source={source.Value}");
        }

        if (approvalStatus.HasValue)
        {
            query.Add($"approvalStatus={approvalStatus.Value}");
        }

        if (!string.IsNullOrWhiteSpace(errorPattern))
        {
            query.Add($"errorPattern={Uri.EscapeDataString(errorPattern.Trim())}");
        }

        if (!string.IsNullOrWhiteSpace(sortBy))
        {
            query.Add($"sortBy={Uri.EscapeDataString(sortBy.Trim())}");
        }

        if (!string.IsNullOrWhiteSpace(sortDir))
        {
            query.Add($"sortDir={Uri.EscapeDataString(sortDir.Trim())}");
        }

        return GetJsonAsync<AdminQuestionsPageViewModel>(
            $"/api/v1/admin/questions/paged?{string.Join('&', query)}",
            cancellationToken);
    }

    public Task<ApiResult<AdminQuestionViewModel>> ApproveAdminQuestionAsync(
        Guid questionId,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, AdminQuestionViewModel>(
            $"/api/v1/admin/questions/{questionId}/approve",
            new { },
            cancellationToken);
    }

    public Task<ApiResult<AdminQuestionViewModel>> RejectAdminQuestionAsync(
        Guid questionId,
        string? reason = null,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, AdminQuestionViewModel>(
            $"/api/v1/admin/questions/{questionId}/reject",
            new { Reason = reason },
            cancellationToken);
    }

    public Task<ApiResult<GenerateQuestionsResultViewModel>> GenerateAdminQuestionsAsync(
        GenerateQuestionsRequestModel request,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<GenerateQuestionsRequestModel, GenerateQuestionsResultViewModel>(
            "/api/v1/admin/questions/generate",
            request,
            cancellationToken);
    }

    public Task<ApiResult<AdminQuestionStatsViewModel>> GetAdminQuestionStatsAsync(
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<AdminQuestionStatsViewModel>("/api/v1/admin/questions/stats", cancellationToken);
    }

    public Task<ApiResult<AdminQuestionViewModel>> CreateAdminQuestionAsync(
        CreateAdminQuestionRequestModel request,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<CreateAdminQuestionRequestModel, AdminQuestionViewModel>(
            "/api/v1/admin/questions",
            request,
            cancellationToken);
    }

    public Task<ApiResult<AdminQuestionViewModel>> UpdateAdminQuestionAsync(
        Guid questionId,
        UpdateAdminQuestionRequestModel request,
        CancellationToken cancellationToken = default)
    {
        return PutJsonAsync<UpdateAdminQuestionRequestModel, AdminQuestionViewModel>(
            $"/api/v1/admin/questions/{questionId}",
            request,
            cancellationToken);
    }

    public Task<ApiResult> DeleteAdminQuestionAsync(
        Guid questionId,
        CancellationToken cancellationToken = default)
    {
        return DeleteEmptyAsync($"/api/v1/admin/questions/{questionId}", cancellationToken);
    }

    public Task<ApiResult<DonationSettingsViewModel>> GetPublicDonationSettingsAsync(
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<DonationSettingsViewModel>("/api/v1/donation-settings", cancellationToken);
    }

    public Task<ApiResult<DonationSettingsViewModel>> GetAdminDonationSettingsAsync(
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<DonationSettingsViewModel>("/api/v1/admin/donation-settings", cancellationToken);
    }

    public Task<ApiResult<DonationSettingsViewModel>> UpdateAdminDonationSettingsAsync(
        UpdateDonationSettingsRequest request,
        CancellationToken cancellationToken = default)
    {
        return PutJsonAsync<UpdateDonationSettingsRequest, DonationSettingsViewModel>(
            "/api/v1/admin/donation-settings",
            request,
            cancellationToken);
    }

    public Task<ApiResult<QuestionCatalogViewModel>> GetQuestionCatalogAsync(
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<QuestionCatalogViewModel>("/api/v1/questions/catalog", cancellationToken);
    }

    public Task<ApiResult<AdminQuestionViewModel>> ContributeQuestionAsync(
        ContributeQuestionRequestModel request,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<ContributeQuestionRequestModel, AdminQuestionViewModel>(
            "/api/v1/questions/contributions",
            request,
            cancellationToken);
    }

    public async Task<ApiResult<ImportQuestionsResultViewModel>> ContributeQuestionsJsonAsync(
        string rawJson,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var content = new StringContent(rawJson ?? string.Empty, Encoding.UTF8, "application/json");
            using HttpResponseMessage response = await _httpClient
                .PostAsync("/api/v1/questions/contributions/import", content, cancellationToken)
                .ConfigureAwait(false);

            return await ReadResultAsync<ImportQuestionsResultViewModel>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult<ImportQuestionsResultViewModel>.Failure(503, CreateConnectionProblem(ex));
        }
    }

    public Task<ApiResult<IReadOnlyList<AdminQuestionViewModel>>> GetMyContributedQuestionsAsync(
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<IReadOnlyList<AdminQuestionViewModel>>(
            $"/api/v1/questions/contributions/mine?skip={Math.Max(0, skip)}&take={Math.Clamp(take, 1, 100)}",
            cancellationToken);
    }

    public Task<ApiResult<ContributorLeaderboardViewModel>> GetContributorLeaderboardAsync(
        int top = 50,
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<ContributorLeaderboardViewModel>(
            $"/api/v1/leaderboards/contributors?top={Math.Clamp(top, 1, 100)}",
            cancellationToken);
    }

    public Task<ApiResult<DonationLeaderboardViewModel>> GetDonationLeaderboardAsync(
        int top = 50,
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<DonationLeaderboardViewModel>(
            $"/api/v1/donation-leaderboard?top={Math.Clamp(top, 1, 100)}",
            cancellationToken);
    }

    public Task<ApiResult<AdminDonationRecordsPageViewModel>> SearchAdminDonationRecordsAsync(
        string? search = null,
        string? sortBy = "amount",
        string? sortDir = "desc",
        int skip = 0,
        int take = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>
        {
            $"skip={Math.Max(0, skip)}",
            $"take={Math.Clamp(take, 1, 100)}"
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");
        }

        if (!string.IsNullOrWhiteSpace(sortBy))
        {
            query.Add($"sortBy={Uri.EscapeDataString(sortBy.Trim())}");
        }

        if (!string.IsNullOrWhiteSpace(sortDir))
        {
            query.Add($"sortDir={Uri.EscapeDataString(sortDir.Trim())}");
        }

        return GetJsonAsync<AdminDonationRecordsPageViewModel>(
            $"/api/v1/admin/donations/records?{string.Join('&', query)}",
            cancellationToken);
    }

    public Task<ApiResult<RecordDonationResultViewModel>> RecordAdminDonationAsync(
        RecordDonationRequestModel request,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<RecordDonationRequestModel, RecordDonationResultViewModel>(
            "/api/v1/admin/donations/records",
            request,
            cancellationToken);
    }

    public Task<ApiResult<DonationRecordViewModel>> UpdateAdminDonationRecordAsync(
        Guid recordId,
        UpdateDonationRecordRequestModel request,
        CancellationToken cancellationToken = default)
    {
        return PutJsonAsync<UpdateDonationRecordRequestModel, DonationRecordViewModel>(
            $"/api/v1/admin/donations/records/{recordId}",
            request,
            cancellationToken);
    }

    public Task<ApiResult> DeleteAdminDonationRecordAsync(
        Guid recordId,
        CancellationToken cancellationToken = default)
    {
        return DeleteEmptyAsync($"/api/v1/admin/donations/records/{recordId}", cancellationToken);
    }

    public Task<ApiResult<UserFeedbackViewModel>> SubmitFeedbackAsync(
        SubmitFeedbackRequestModel request,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<SubmitFeedbackRequestModel, UserFeedbackViewModel>(
            "/api/v1/feedbacks",
            request,
            cancellationToken);
    }

    public Task<ApiResult<IReadOnlyList<UserFeedbackViewModel>>> GetMyFeedbacksAsync(
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<IReadOnlyList<UserFeedbackViewModel>>(
            $"/api/v1/feedbacks/mine?skip={Math.Max(0, skip)}&take={Math.Clamp(take, 1, 100)}",
            cancellationToken);
    }

    public Task<ApiResult<AdminFeedbacksPageViewModel>> SearchAdminFeedbacksAsync(
        string? search = null,
        int? category = null,
        int? status = null,
        string? sortBy = "createdAt",
        string? sortDir = "desc",
        int skip = 0,
        int take = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>
        {
            $"skip={Math.Max(0, skip)}",
            $"take={Math.Clamp(take, 1, 100)}"
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");
        }

        if (category.HasValue)
        {
            query.Add($"category={category.Value}");
        }

        if (status.HasValue)
        {
            query.Add($"status={status.Value}");
        }

        if (!string.IsNullOrWhiteSpace(sortBy))
        {
            query.Add($"sortBy={Uri.EscapeDataString(sortBy.Trim())}");
        }

        if (!string.IsNullOrWhiteSpace(sortDir))
        {
            query.Add($"sortDir={Uri.EscapeDataString(sortDir.Trim())}");
        }

        return GetJsonAsync<AdminFeedbacksPageViewModel>(
            $"/api/v1/admin/feedbacks/paged?{string.Join('&', query)}",
            cancellationToken);
    }

    public Task<ApiResult<UserFeedbackViewModel>> ResolveAdminFeedbackAsync(
        Guid feedbackId,
        ResolveFeedbackRequestModel request,
        CancellationToken cancellationToken = default)
    {
        return PutJsonAsync<ResolveFeedbackRequestModel, UserFeedbackViewModel>(
            $"/api/v1/admin/feedbacks/{feedbackId}",
            request,
            cancellationToken);
    }

    public Task<ApiResult> DeleteAdminFeedbackAsync(
        Guid feedbackId,
        CancellationToken cancellationToken = default)
    {
        return DeleteEmptyAsync($"/api/v1/admin/feedbacks/{feedbackId}", cancellationToken);
    }

    public async Task<ApiResult<ImportQuestionsResultViewModel>> ImportAdminQuestionsAsync(
        string rawJson,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var content = new StringContent(rawJson ?? string.Empty, Encoding.UTF8, "application/json");
            using HttpResponseMessage response = await _httpClient
                .PostAsync("/api/v1/admin/questions/import", content, cancellationToken)
                .ConfigureAwait(false);

            return await ReadResultAsync<ImportQuestionsResultViewModel>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult<ImportQuestionsResultViewModel>.Failure(503, CreateConnectionProblem(ex));
        }
    }

    public Task<ApiResult<SampleSeedStatusViewModel>> GetSampleSeedStatusAsync(
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<SampleSeedStatusViewModel>(
            "/api/v1/admin/questions/sample-seed",
            cancellationToken);
    }

    public async Task<ApiResult<ImportSampleQuestionsResultViewModel>> ImportSampleQuestionsAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .PostAsync("/api/v1/admin/questions/sample-seed/import", content: null, cancellationToken)
                .ConfigureAwait(false);

            return await ReadResultAsync<ImportSampleQuestionsResultViewModel>(response, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult<ImportSampleQuestionsResultViewModel>.Failure(503, CreateConnectionProblem(ex));
        }
    }

    public Task<ApiResult<AdminUsersPageViewModel>> GetAdminUsersAsync(
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default)
    {
        string encodedSearch = string.IsNullOrWhiteSpace(search)
            ? string.Empty
            : $"&search={Uri.EscapeDataString(search.Trim())}";

        return GetJsonAsync<AdminUsersPageViewModel>(
            $"/api/v1/admin/users?skip={skip}&take={take}{encodedSearch}",
            cancellationToken);
    }

    public Task<ApiResult<AdminUsersPageViewModel>> SearchAdminUsersAsync(
        string? search = null,
        string? role = null,
        bool? verified = null,
        bool? locked = null,
        string? sortBy = "createdAt",
        string? sortDir = "desc",
        int skip = 0,
        int take = 20,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>
        {
            $"skip={Math.Max(0, skip)}",
            $"take={Math.Clamp(take, 1, 100)}"
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            query.Add($"role={Uri.EscapeDataString(role.Trim())}");
        }

        if (verified.HasValue)
        {
            query.Add($"verified={(verified.Value ? "true" : "false")}");
        }

        if (locked.HasValue)
        {
            query.Add($"locked={(locked.Value ? "true" : "false")}");
        }

        if (!string.IsNullOrWhiteSpace(sortBy))
        {
            query.Add($"sortBy={Uri.EscapeDataString(sortBy.Trim())}");
        }

        if (!string.IsNullOrWhiteSpace(sortDir))
        {
            query.Add($"sortDir={Uri.EscapeDataString(sortDir.Trim())}");
        }

        return GetJsonAsync<AdminUsersPageViewModel>(
            $"/api/v1/admin/users?{string.Join('&', query)}",
            cancellationToken);
    }

    public Task<ApiResult<AdminUserViewModel>> UpdateAdminUserAsync(
        Guid userId,
        UpdateAdminUserRequestModel request,
        CancellationToken cancellationToken = default)
    {
        return PutJsonAsync<UpdateAdminUserRequestModel, AdminUserViewModel>(
            $"/api/v1/admin/users/{userId}",
            request,
            cancellationToken);
    }

    public async Task<ApiResult<AdminUserViewModel>> UpdateAdminUserRoleAsync(
        Guid userId,
        string role,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/admin/users/{userId}/role")
            {
                Content = JsonContent.Create(new { Role = role }, options: JsonOptions)
            };

            using HttpResponseMessage response = await _httpClient
                .SendAsync(request, cancellationToken)
                .ConfigureAwait(false);

            return await ReadResultAsync<AdminUserViewModel>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult<AdminUserViewModel>.Failure(503, CreateConnectionProblem(ex));
        }
    }

    public Task<ApiResult<AdminUserViewModel>> LockAdminUserAsync(
        Guid userId,
        int durationMinutes = 1440,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, AdminUserViewModel>(
            $"/api/v1/admin/users/{userId}/lock",
            new { DurationMinutes = durationMinutes },
            cancellationToken);
    }

    public Task<ApiResult<AdminUserViewModel>> UnlockAdminUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return PostEmptyAsync<AdminUserViewModel>($"/api/v1/admin/users/{userId}/unlock", cancellationToken);
    }

    public Task<ApiResult> DeleteAdminUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return DeleteEmptyAsync($"/api/v1/admin/users/{userId}", cancellationToken);
    }

    public Task<ApiResult<VisitorStatsViewModel>> GetAdminVisitorStatsAsync(
        int days = 30,
        CancellationToken cancellationToken = default)
    {
        int clamped = Math.Clamp(days, 1, 90);
        return GetJsonAsync<VisitorStatsViewModel>($"/api/v1/admin/analytics/visitors?days={clamped}", cancellationToken);
    }

    public Task<ApiResult<AccessTracePageViewModel>> GetAdminAccessTracesAsync(
        string? search = null,
        string? ip = null,
        bool? authenticatedOnly = null,
        int days = 30,
        int page = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>
        {
            $"days={Math.Clamp(days, 1, 90)}",
            $"page={Math.Max(1, page)}",
            $"pageSize={Math.Clamp(pageSize, 10, 100)}"
        };

        if (!string.IsNullOrWhiteSpace(search))
        {
            query.Add($"search={Uri.EscapeDataString(search.Trim())}");
        }

        if (!string.IsNullOrWhiteSpace(ip))
        {
            query.Add($"ip={Uri.EscapeDataString(ip.Trim())}");
        }

        if (authenticatedOnly.HasValue)
        {
            query.Add($"authenticatedOnly={(authenticatedOnly.Value ? "true" : "false")}");
        }

        return GetJsonAsync<AccessTracePageViewModel>(
            $"/api/v1/admin/analytics/traces?{string.Join('&', query)}",
            cancellationToken);
    }

    public Task<ApiResult<IReadOnlyList<UserSessionViewModel>>> GetMySessionsAsync(
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<IReadOnlyList<UserSessionViewModel>>("/api/v1/auth/sessions", cancellationToken);
    }

    public Task<ApiResult> RevokeMySessionAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        return DeleteEmptyAsync($"/api/v1/auth/sessions/{sessionId}", cancellationToken);
    }

    public Task<ApiResult<RevokeSessionsResponseViewModel>> RevokeOtherSessionsAsync(
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, RevokeSessionsResponseViewModel>(
            "/api/v1/auth/sessions/revoke-others",
            new { },
            cancellationToken);
    }

    public Task<ApiResult<IReadOnlyList<UserSessionViewModel>>> GetAdminUserSessionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<IReadOnlyList<UserSessionViewModel>>($"/api/v1/admin/users/{userId}/sessions", cancellationToken);
    }

    public Task<ApiResult> RevokeAdminUserSessionAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        return DeleteEmptyAsync($"/api/v1/admin/users/{userId}/sessions/{sessionId}", cancellationToken);
    }

    public Task<ApiResult<RevokeSessionsResponseViewModel>> RevokeAdminAllUserSessionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, RevokeSessionsResponseViewModel>(
            $"/api/v1/admin/users/{userId}/sessions/revoke-all",
            new { },
            cancellationToken);
    }

    public Task<ApiResult<AiUsagePolicyViewModel>> GetAdminAiUsagePolicyAsync(
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<AiUsagePolicyViewModel>("/api/v1/admin/ai-usage/policy", cancellationToken);
    }

    public Task<ApiResult<AiUsagePolicyViewModel>> UpdateAdminAiUsagePolicyAsync(
        UpdateAiUsagePolicyRequest request,
        CancellationToken cancellationToken = default)
    {
        return PutJsonAsync<UpdateAiUsagePolicyRequest, AiUsagePolicyViewModel>(
            "/api/v1/admin/ai-usage/policy",
            request,
            cancellationToken);
    }

    public Task<ApiResult<AiUsageSummaryViewModel>> GetAdminAiUsageSummaryAsync(
        DateTimeOffset? fromUtc = null,
        DateTimeOffset? toUtc = null,
        int top = 10,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string> { $"top={Math.Clamp(top, 1, 50)}" };
        if (fromUtc.HasValue)
        {
            query.Add($"from={Uri.EscapeDataString(fromUtc.Value.ToString("O"))}");
        }

        if (toUtc.HasValue)
        {
            query.Add($"to={Uri.EscapeDataString(toUtc.Value.ToString("O"))}");
        }

        return GetJsonAsync<AiUsageSummaryViewModel>(
            $"/api/v1/admin/ai-usage/summary?{string.Join('&', query)}",
            cancellationToken);
    }

    public Task<ApiResult<IReadOnlyList<AiUserLimitOverrideViewModel>>> ListAdminAiUserLimitOverridesAsync(
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<IReadOnlyList<AiUserLimitOverrideViewModel>>(
            "/api/v1/admin/ai-usage/overrides",
            cancellationToken);
    }

    public Task<ApiResult<AiUserLimitOverrideViewModel>> SetAdminAiUserLimitOverrideAsync(
        SetAiUserLimitOverrideRequest request,
        CancellationToken cancellationToken = default)
    {
        return PutJsonAsync<SetAiUserLimitOverrideRequest, AiUserLimitOverrideViewModel>(
            "/api/v1/admin/ai-usage/overrides",
            request,
            cancellationToken);
    }

    public Task<ApiResult> RemoveAdminAiUserLimitOverrideAsync(
        Guid userId,
        string feature,
        CancellationToken cancellationToken = default)
    {
        return DeleteEmptyAsync(
            $"/api/v1/admin/ai-usage/overrides/{userId}/{Uri.EscapeDataString(feature)}",
            cancellationToken);
    }

    private async Task<ApiResult> DeleteEmptyAsync(
        string uri,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .DeleteAsync(uri, cancellationToken)
                .ConfigureAwait(false);

            int statusCode = (int)response.StatusCode;
            if (response.IsSuccessStatusCode)
            {
                return ApiResult.Success(statusCode);
            }

            ApiProblemDetails problem = await ParseProblemAsync(response, cancellationToken).ConfigureAwait(false);
            return ApiResult.Failure(statusCode, problem);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult.Failure(503, CreateConnectionProblem(ex));
        }
    }

    public Task<ApiResult<IReadOnlyList<DictationPackListItemViewModel>>> GetDictationPacksAsync(
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<IReadOnlyList<DictationPackListItemViewModel>>(
            "/api/v1/dictation/packs",
            cancellationToken);
    }

    public Task<ApiResult<DictationPackDetailViewModel>> GetDictationPackDetailAsync(
        Guid packId,
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<DictationPackDetailViewModel>(
            $"/api/v1/dictation/packs/{packId}",
            cancellationToken);
    }

    public Task<ApiResult<DictationEvaluationResultViewModel>> SubmitDictationAttemptAsync(
        Guid itemId,
        string submittedText,
        CancellationToken cancellationToken = default)
    {
        return PostJsonAsync<object, DictationEvaluationResultViewModel>(
            $"/api/v1/dictation/items/{itemId}/submit",
            new { submittedText },
            cancellationToken);
    }

    public Task<ApiResult<IReadOnlyList<DictationPackListItemViewModel>>> GetAdminDictationPacksAsync(
        CancellationToken cancellationToken = default)
    {
        return GetJsonAsync<IReadOnlyList<DictationPackListItemViewModel>>(
            "/api/v1/admin/dictation/packs",
            cancellationToken);
    }

    public async Task<ApiResult<ImportDictationZipResultViewModel>> ImportDictationZipAsync(
        byte[] zipBytes,
        string fileName,
        string title,
        string contentLevel,
        string? description,
        bool isPublished = true,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using var multipart = new MultipartFormDataContent();
            using var fileContent = new ByteArrayContent(zipBytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/zip");
            multipart.Add(fileContent, "file", string.IsNullOrWhiteSpace(fileName) ? "dictation.zip" : fileName);
            multipart.Add(new StringContent(title), "title");
            multipart.Add(new StringContent(contentLevel), "contentLevel");
            multipart.Add(new StringContent(description ?? string.Empty), "description");
            multipart.Add(new StringContent(isPublished ? "true" : "false"), "isPublished");

            using HttpResponseMessage response = await _httpClient
                .PostAsync("/api/v1/admin/dictation/import-zip", multipart, cancellationToken)
                .ConfigureAwait(false);

            return await ReadResultAsync<ImportDictationZipResultViewModel>(response, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult<ImportDictationZipResultViewModel>.Failure(503, CreateConnectionProblem(ex));
        }
    }

    public async Task<ApiResult> ToggleDictationPackVisibilityAsync(
        Guid packId,
        bool isPublished,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpRequestMessage requestMessage = new(
                HttpMethod.Patch,
                $"/api/v1/admin/dictation/packs/{packId}/visibility")
            {
                Content = JsonContent.Create(new { isPublished }, options: JsonOptions)
            };

            using HttpResponseMessage response = await _httpClient
                .SendAsync(requestMessage, cancellationToken)
                .ConfigureAwait(false);

            int statusCode = (int)response.StatusCode;
            if (response.IsSuccessStatusCode)
            {
                return ApiResult.Success(statusCode);
            }

            ApiProblemDetails problem = await ParseProblemAsync(response, cancellationToken).ConfigureAwait(false);
            return ApiResult.Failure(statusCode, problem);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult.Failure(503, CreateConnectionProblem(ex));
        }
    }

    public async Task<ApiResult> DeleteDictationPackAsync(
        Guid packId,
        CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .DeleteAsync($"/api/v1/admin/dictation/packs/{packId}", cancellationToken)
                .ConfigureAwait(false);

            int statusCode = (int)response.StatusCode;
            if (response.IsSuccessStatusCode)
            {
                return ApiResult.Success(statusCode);
            }

            ApiProblemDetails problem = await ParseProblemAsync(response, cancellationToken).ConfigureAwait(false);
            return ApiResult.Failure(statusCode, problem);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult.Failure(503, CreateConnectionProblem(ex));
        }
    }

    public async Task<ApiResult<byte[]>> DownloadSampleDictationZipAsync(
        CancellationToken cancellationToken = default)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .GetAsync("/api/v1/admin/dictation/sample-zip", cancellationToken)
                .ConfigureAwait(false);

            int statusCode = (int)response.StatusCode;
            if (response.IsSuccessStatusCode)
            {
                byte[] bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
                return ApiResult<byte[]>.Success(bytes, statusCode);
            }

            ApiProblemDetails problem = await ParseProblemAsync(response, cancellationToken).ConfigureAwait(false);
            return ApiResult<byte[]>.Failure(statusCode, problem);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult<byte[]>.Failure(503, CreateConnectionProblem(ex));
        }
    }

    private async Task<ApiResult<TResponse>> GetJsonAsync<TResponse>(
        string uri,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .GetAsync(uri, cancellationToken)
                .ConfigureAwait(false);

            return await ReadResultAsync<TResponse>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult<TResponse>.Failure(503, CreateConnectionProblem(ex));
        }
    }

    private async Task<ApiResult> GetNoContentAsync(
        string uri,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .GetAsync(uri, cancellationToken)
                .ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                return ApiResult.Success((int)response.StatusCode);
            }

            ApiProblemDetails problem = await ParseProblemAsync(response, cancellationToken).ConfigureAwait(false);
            return ApiResult.Failure((int)response.StatusCode, problem);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult.Failure(503, CreateConnectionProblem(ex));
        }
    }

    private async Task<ApiResult> PostJsonNoContentAsync<TRequest>(
        string uri,
        TRequest payload,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .PostAsJsonAsync(uri, payload, JsonOptions, cancellationToken)
                .ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                return ApiResult.Success((int)response.StatusCode);
            }

            ApiProblemDetails problem = await ParseProblemAsync(response, cancellationToken).ConfigureAwait(false);
            return ApiResult.Failure((int)response.StatusCode, problem);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult.Failure(503, CreateConnectionProblem(ex));
        }
    }

    private async Task<ApiResult<TResponse>> PostJsonAsync<TRequest, TResponse>(
        string uri,
        TRequest payload,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .PostAsJsonAsync(uri, payload, JsonOptions, cancellationToken)
                .ConfigureAwait(false);

            return await ReadResultAsync<TResponse>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult<TResponse>.Failure(503, CreateConnectionProblem(ex));
        }
    }

    private async Task<ApiResult<TResponse>> PutJsonAsync<TRequest, TResponse>(
        string uri,
        TRequest payload,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .PutAsJsonAsync(uri, payload, JsonOptions, cancellationToken)
                .ConfigureAwait(false);

            return await ReadResultAsync<TResponse>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult<TResponse>.Failure(503, CreateConnectionProblem(ex));
        }
    }

    private async Task<ApiResult<TResponse>> PatchJsonAsync<TRequest, TResponse>(
        string uri,
        TRequest payload,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpRequestMessage requestMessage = new(HttpMethod.Patch, uri)
            {
                Content = JsonContent.Create(payload, options: JsonOptions)
            };

            using HttpResponseMessage response = await _httpClient
                .SendAsync(requestMessage, cancellationToken)
                .ConfigureAwait(false);

            return await ReadResultAsync<TResponse>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult<TResponse>.Failure(503, CreateConnectionProblem(ex));
        }
    }

    private async Task<ApiResult<TResponse>> PostEmptyAsync<TResponse>(
        string uri,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpResponseMessage response = await _httpClient
                .PostAsync(uri, content: null, cancellationToken)
                .ConfigureAwait(false);

            return await ReadResultAsync<TResponse>(response, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return ApiResult<TResponse>.Failure(503, CreateConnectionProblem(ex));
        }
    }

    private static async Task<ApiResult<TResponse>> ReadResultAsync<TResponse>(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        int statusCode = (int)response.StatusCode;
        if (response.IsSuccessStatusCode)
        {
            TResponse? data = await response.Content
                .ReadFromJsonAsync<TResponse>(JsonOptions, cancellationToken)
                .ConfigureAwait(false);

            if (data is null)
            {
                return ApiResult<TResponse>.Failure(
                    statusCode,
                    new ApiProblemDetails
                    {
                        Title = "Phản hồi trống",
                        Status = statusCode,
                        Detail = "Máy chủ không trả về dữ liệu hợp lệ."
                    });
            }

            return ApiResult<TResponse>.Success(data, statusCode);
        }

        ApiProblemDetails problem = await ParseProblemAsync(response, cancellationToken).ConfigureAwait(false);
        return ApiResult<TResponse>.Failure(statusCode, problem);
    }

    private static async Task<ApiProblemDetails> ParseProblemAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        int statusCode = (int)response.StatusCode;
        string raw = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (!string.IsNullOrWhiteSpace(raw))
        {
            try
            {
                ApiProblemDetails? parsed = JsonSerializer.Deserialize<ApiProblemDetails>(raw, JsonOptions);
                if (parsed is not null &&
                    (!string.IsNullOrWhiteSpace(parsed.Title) ||
                     !string.IsNullOrWhiteSpace(parsed.Detail) ||
                     !string.IsNullOrWhiteSpace(parsed.ErrorCode)))
                {
                    parsed.Status ??= statusCode;
                    return parsed;
                }
            }
            catch (JsonException)
            {
                // Fall back to raw text summary when response is not RFC 7807 JSON.
            }
        }

        return new ApiProblemDetails
        {
            Title = $"Lỗi HTTP {statusCode}",
            Status = statusCode,
            Detail = string.IsNullOrWhiteSpace(raw)
                ? "Yêu cầu không thể thực hiện. Vui lòng thử lại."
                : raw
        };
    }

    private static ApiProblemDetails CreateConnectionProblem(Exception exception)
    {
        return new ApiProblemDetails
        {
            Title = "Không thể kết nối máy chủ API",
            Status = 503,
            ErrorCode = "Network.Unavailable",
            Detail = exception is TaskCanceledException
                ? "Hết thời gian chờ phản hồi từ máy chủ."
                : "Dịch vụ API hiện chưa sẵn sàng. Vui lòng kiểm tra lại kết nối."
        };
    }
}
