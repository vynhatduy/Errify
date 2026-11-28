using Errify.Web.Models;

namespace Errify.Web.Services.Api;

public interface IErrifyApiClient
{
    Task<ApiResult<AuthUserResponse>> RegisterAsync(string email, string password, CancellationToken cancellationToken = default);

    Task<ApiResult<AuthUserResponse>> LoginAsync(string email, string password, CancellationToken cancellationToken = default);

    Task<ApiResult<AuthUserResponse>> RefreshAsync(CancellationToken cancellationToken = default);

    Task<ApiResult> LogoutAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<AuthUserResponse>> GetAuthMeAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<UserProfileViewModel>> GetMeAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<GamificationProfileViewModel>> GetGamificationProfileAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<IReadOnlyList<UserErrorSummaryViewModel>>> GetMyErrorAnalysisAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<LearningSessionViewModel>> StartSessionAsync(
        int questionCount = 5,
        string? contentLevel = null,
        CancellationToken cancellationToken = default);

    Task<ApiResult<LearningSessionViewModel>> GetSessionAsync(Guid sessionId, CancellationToken cancellationToken = default);

    Task<ApiResult<SubmitAnswerResultViewModel>> SubmitAnswerAsync(
        Guid sessionId,
        Guid questionId,
        Guid answerOptionId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<DailyReviewQueueViewModel>> GetTodayDailyReviewAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<DailyReviewQueueViewModel>> GenerateDailyReviewAsync(
        int targetQuestionCount = 12,
        CancellationToken cancellationToken = default);

    IAsyncEnumerable<string> StreamTutorChatAsync(
        Guid sessionId,
        Guid questionId,
        string message,
        CancellationToken cancellationToken = default);

    Task<ApiResult<TranscribedSpeechViewModel>> TranscribeSpeechAsync(
        byte[] audioBytes,
        string fileName,
        string contentType,
        string language = "en",
        CancellationToken cancellationToken = default);

    Task<ApiResult<IReadOnlyList<NotificationViewModel>>> GetNotificationsAsync(
        int limit = 50,
        CancellationToken cancellationToken = default);

    Task<ApiResult<NotificationViewModel>> MarkNotificationAsReadAsync(
        Guid notificationId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminAiSettingsViewModel>> GetAdminAiSettingsAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<AdminAiSettingsViewModel>> UpdateAdminAiSettingsAsync(
        UpdateAdminAiSettingsRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AiConnectionTestResultViewModel>> TestAdminAiConnectionAsync(
        string? provider,
        string? baseUrl,
        string? apiKey,
        string? model,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AiProviderModelsResultViewModel>> ListAdminAiModelsAsync(
        string? provider,
        string? baseUrl,
        string? apiKey,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AiPlaygroundResultViewModel>> RunAdminAiPlaygroundAsync(
        string prompt,
        string? systemPrompt,
        string? provider,
        string? baseUrl,
        string? apiKey,
        string? model,
        CancellationToken cancellationToken = default);

    Task<ApiResult<IReadOnlyList<AdminQuestionViewModel>>> ListAdminQuestionsAsync(
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<ApiResult<GenerateQuestionsResultViewModel>> GenerateAdminQuestionsAsync(
        GenerateQuestionsRequestModel request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminQuestionStatsViewModel>> GetAdminQuestionStatsAsync(
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminQuestionViewModel>> CreateAdminQuestionAsync(
        CreateAdminQuestionRequestModel request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<ImportQuestionsResultViewModel>> ImportAdminQuestionsAsync(
        string rawJson,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminUsersPageViewModel>> GetAdminUsersAsync(
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminUserViewModel>> UpdateAdminUserRoleAsync(
        Guid userId,
        string role,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminUserViewModel>> UnlockAdminUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);
}
