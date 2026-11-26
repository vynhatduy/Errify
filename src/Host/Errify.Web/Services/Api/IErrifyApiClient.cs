using Errify.Web.Models;

namespace Errify.Web.Services.Api;

public interface IErrifyApiClient
{
    Task<ApiResult<AuthUserResponse>> RegisterAsync(string email, string password, CancellationToken cancellationToken = default);

    Task<ApiResult<AuthUserResponse>> LoginAsync(string email, string password, CancellationToken cancellationToken = default);

    Task<ApiResult<AuthUserResponse>> RefreshAsync(CancellationToken cancellationToken = default);

    Task<ApiResult> LogoutAsync(CancellationToken cancellationToken = default);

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
}
