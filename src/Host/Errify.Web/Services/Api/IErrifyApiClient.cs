using Errify.Web.Models;

namespace Errify.Web.Services.Api;

public interface IErrifyApiClient
{
    Task<ApiResult<AuthUserResponse>> RegisterAsync(string email, string password, CancellationToken cancellationToken = default);

    Task<ApiResult<AuthUserResponse>> LoginAsync(string email, string password, CancellationToken cancellationToken = default);

    Task<ApiResult<AuthUserResponse>> RefreshAsync(CancellationToken cancellationToken = default);

    Task<ApiResult> LogoutAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<AuthUserResponse>> GetAuthMeAsync(CancellationToken cancellationToken = default);

    Task<ApiResult> VerifyEmailAsync(string email, string token, CancellationToken cancellationToken = default);

    Task<ApiResult> ResendEmailOtpAsync(string? email = null, CancellationToken cancellationToken = default);

    Task<ApiResult<VerificationPolicyViewModel>> GetVerificationPolicyAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<AdminAuthSettingsViewModel>> GetAdminAuthSettingsAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<AdminAuthSettingsViewModel>> UpdateAdminAuthSettingsAsync(
        UpdateAdminAuthSettingsRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult> TestAdminSmtpEmailAsync(string targetEmail, CancellationToken cancellationToken = default);

    Task<ApiResult<UserAccountInfoViewModel>> GetAccountInfoAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<UserAccountInfoViewModel>> UpdateAccountInfoAsync(
        UpdateAccountInfoRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult> ChangePasswordAsync(
        ChangePasswordRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult> ForgotPasswordAsync(
        string email,
        string? resetBaseUrl = null,
        CancellationToken cancellationToken = default);

    Task<ApiResult> ValidateResetPasswordTokenAsync(
        string token,
        CancellationToken cancellationToken = default);

    Task<ApiResult> ResetPasswordAsync(
        string token,
        string newPassword,
        CancellationToken cancellationToken = default);

    Task<ApiResult<UserProfileViewModel>> GetMeAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<UserDataExportViewModel>> ExportMyDataAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<UserProfileViewModel>> UpdateMySettingsAsync(
        UpdateUserSettingsRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<UserProfileViewModel>> UpdateMyPrivacyAsync(
        UpdateUserPrivacyRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<IReadOnlyList<UserDirectoryItemViewModel>>> SearchUsersAsync(
        string query,
        int take = 8,
        CancellationToken cancellationToken = default);

    Task<ApiResult<PublicUserProfileViewModel>> GetPublicUserProfileAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<GamificationProfileViewModel>> GetGamificationProfileAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<MyCardsCollectionViewModel>> GetMyCardsAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<MyCardsCollectionViewModel>> GetCardsCatalogOrCollectionAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<CardDetailViewModel>> GetCardDetailAsync(Guid cardId, CancellationToken cancellationToken = default);

    Task<ApiResult<CardDetailViewModel>> ReviewUserCardAsync(
        Guid cardId,
        bool remembered,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<CardDetailViewModel>.Failure(501, new ApiProblemDetails { Title = "Not Implemented" }));

    Task<ApiResult<IReadOnlyList<UserErrorSummaryViewModel>>> GetMyErrorAnalysisAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<LearningSessionViewModel>> StartSessionAsync(
        int questionCount = 5,
        string? contentLevel = null,
        CancellationToken cancellationToken = default);

    Task<ApiResult<LearningSessionViewModel>> StartCardPracticeSessionAsync(
        Guid cardId,
        string errorPatternCode,
        int questionCount = 5,
        string? contentLevel = null,
        CancellationToken cancellationToken = default);

    Task<ApiResult<GuestQuotaViewModel>> GetGuestQuotaAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<GuestPracticeQuestionsViewModel>> GetGuestQuestionsAsync(
        int questionCount = 3,
        string? contentLevel = null,
        string? errorPatternCode = null,
        CancellationToken cancellationToken = default);

    Task<ApiResult<GuestEvaluateResultViewModel>> EvaluateGuestAnswerAsync(
        Guid questionId,
        Guid answerOptionId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<LearningSessionViewModel>> GetSessionAsync(Guid sessionId, CancellationToken cancellationToken = default);

    Task<ApiResult<TodayPracticeSummaryViewModel>> GetTodayPracticeSummaryAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<TodayPracticeSummaryViewModel>.Success(
            new TodayPracticeSummaryViewModel(0, 0, 0, 0),
            200));

    Task<ApiResult<SubmitAnswerResultViewModel>> SubmitAnswerAsync(
        Guid sessionId,
        Guid questionId,
        Guid answerOptionId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<ReflexSessionViewModel>> StartReflexSessionAsync(
        int clusterCount = 3,
        int questionsPerCluster = 3,
        string? contentLevel = null,
        CancellationToken cancellationToken = default);

    Task<ApiResult<ReflexSessionViewModel>> StartReflexSessionAsync(
        int clusterCount,
        int questionsPerCluster,
        string? contentLevel,
        int? questionCount,
        string? tenseGroup,
        CancellationToken cancellationToken = default)
        => StartReflexSessionAsync(clusterCount, questionsPerCluster, contentLevel, cancellationToken);

    Task<ApiResult<ReflexSessionViewModel>> GetReflexSessionAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<ReflexAttemptResultViewModel>> SubmitReflexAttemptAsync(
        Guid sessionId,
        Guid questionId,
        string? submittedText,
        Guid? submittedOptionId = null,
        CancellationToken cancellationToken = default,
        int? responseTimeMs = null);

    Task<ApiResult<AdminReflexQuestionPageViewModel>> GetAdminReflexQuestionsAsync(
        string? signalTag = null,
        string? tenseGroup = null,
        string? search = null,
        int page = 1,
        int pageSize = 20,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminReflexQuestionViewModel>> CreateAdminReflexQuestionAsync(
        UpsertAdminReflexQuestionRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminReflexQuestionViewModel>> UpdateAdminReflexQuestionAsync(
        Guid id,
        UpsertAdminReflexQuestionRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult> DeleteAdminReflexQuestionAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    Task<ApiResult<ImportReflexQuestionsResultViewModel>> ImportAdminReflexQuestionsAsync(
        string rawJson,
        CancellationToken cancellationToken = default);

    Task<ApiResult<DailyReviewQueueViewModel>> GetTodayDailyReviewAsync(CancellationToken cancellationToken = default);

    Task<ApiResult<DailyReviewQueueViewModel>> GenerateDailyReviewAsync(
        int targetQuestionCount = 12,
        CancellationToken cancellationToken = default);

    Task<ApiResult<DailyReviewQueueViewModel>> GenerateDailyReviewAsync(
        int targetQuestionCount,
        string? contentLevel,
        bool forceRegenerate = false,
        CancellationToken cancellationToken = default) =>
        GenerateDailyReviewAsync(targetQuestionCount, cancellationToken);

    Task<ApiResult<SubmitDailyReviewAnswerViewModel>> SubmitDailyReviewAnswerAsync(
        Guid queueId,
        Guid itemId,
        Guid submittedOptionId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<SubmitDailyReviewAnswerViewModel>.Failure(
            501,
            new ApiProblemDetails { Title = "Not Implemented", Detail = "SubmitDailyReviewAnswerAsync is not implemented." }));

    IAsyncEnumerable<string> StreamTutorChatAsync(
        Guid sessionId,
        Guid questionId,
        string message,
        CancellationToken cancellationToken = default);

    IAsyncEnumerable<string> StreamTutorChatAsync(
        Guid sessionId,
        Guid questionId,
        string message,
        IReadOnlyList<TutorChatTurnViewModel>? history,
        CancellationToken cancellationToken = default) =>
        StreamTutorChatAsync(sessionId, questionId, message, cancellationToken);

    IAsyncEnumerable<string> StreamTutorChatAsync(
        Guid sessionId,
        Guid questionId,
        string message,
        IReadOnlyList<TutorChatTurnViewModel>? history,
        Guid? conversationId,
        CancellationToken cancellationToken = default) =>
        StreamTutorChatAsync(sessionId, questionId, message, history, cancellationToken);

    Task<ApiResult<IReadOnlyList<TutorConversationSummaryViewModel>>> GetTutorConversationsAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<IReadOnlyList<TutorConversationSummaryViewModel>>.Success([], 200));

    Task<ApiResult<TutorConversationDetailViewModel>> GetTutorConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<TutorConversationDetailViewModel>.Failure(404, new ApiProblemDetails { Title = "Not Found" }));

    Task<ApiResult<TutorConversationDetailViewModel>> CreateTutorConversationAsync(
        string? title = null,
        string? mode = "General",
        Guid? sessionId = null,
        Guid? questionId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<TutorConversationDetailViewModel>.Failure(501, new ApiProblemDetails { Title = "Not Implemented" }));

    Task<ApiResult> DeleteTutorConversationAsync(
        Guid conversationId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult.Success(204));

    Task<ApiResult<IReadOnlyList<UserStudyCardViewModel>>> GetStudyCardsAsync(
        bool dueOnly = false,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<IReadOnlyList<UserStudyCardViewModel>>.Success([], 200));

    Task<ApiResult<UserStudyCardViewModel>> SaveStudyCardAsync(
        string title,
        string frontContent,
        string backExplanation,
        string? exampleSentence = null,
        string? errorPatternCode = null,
        Guid? sourceConversationId = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<UserStudyCardViewModel>.Failure(501, new ApiProblemDetails { Title = "Not Implemented" }));

    Task<ApiResult<UserStudyCardViewModel>> ReviewStudyCardAsync(
        Guid cardId,
        bool remembered,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<UserStudyCardViewModel>.Failure(501, new ApiProblemDetails { Title = "Not Implemented" }));

    Task<ApiResult> DeleteStudyCardAsync(
        Guid cardId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult.Success(204));

    Task<ApiResult<DailyFiveMinutePlanViewModel>> GetDailyFiveMinutePlanAsync(
        string? level = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<DailyFiveMinutePlanViewModel>.Failure(501, new ApiProblemDetails { Title = "Not Implemented" }));

    Task<ApiResult<DailyPlanQuestionViewModel>> GetExtraDailyPlanQuestionAsync(
        string? contentLevel = null,
        IReadOnlyCollection<Guid>? excludeQuestionIds = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<DailyPlanQuestionViewModel>.Failure(501, new ApiProblemDetails { Title = "Not Implemented" }));

    Task<ApiResult<DailyPlanPracticeEvaluationViewModel>> SubmitDailyPlanPracticeAsync(
        Guid questionId,
        Guid submittedOptionId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<DailyPlanPracticeEvaluationViewModel>.Failure(501, new ApiProblemDetails { Title = "Not Implemented" }));

    Task<ApiResult<DailyFiveMinuteCompleteResultViewModel>> CompleteDailyFiveMinutePlanAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<DailyFiveMinuteCompleteResultViewModel>.Failure(501, new ApiProblemDetails { Title = "Not Implemented" }));

    Task<ApiResult<TutorReminderPreferenceViewModel>> UpdateTutorReminderAsync(
        bool enabled,
        string reminderTimeLocal,
        string? timeZoneId = "Asia/Ho_Chi_Minh",
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ApiResult<TutorReminderPreferenceViewModel>.Failure(501, new ApiProblemDetails { Title = "Not Implemented" }));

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

    Task<ApiResult<AiTtsTestResultViewModel>> TestAdminAiTtsAsync(
        string text,
        string? voice,
        bool? useRealAi,
        string? provider,
        string? baseUrl,
        string? apiKey,
        string? ttsModel,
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

    Task<ApiResult<AdminQuestionsPageViewModel>> SearchAdminQuestionsAsync(
        string? search = null,
        int? level = null,
        int? source = null,
        string? errorPattern = null,
        string? sortBy = "updatedAt",
        string? sortDir = "desc",
        int skip = 0,
        int take = 20,
        int? approvalStatus = null,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminQuestionViewModel>> ApproveAdminQuestionAsync(
        Guid questionId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminQuestionViewModel>> RejectAdminQuestionAsync(
        Guid questionId,
        string? reason = null,
        CancellationToken cancellationToken = default);

    Task<ApiResult<GenerateQuestionsResultViewModel>> GenerateAdminQuestionsAsync(
        GenerateQuestionsRequestModel request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminQuestionStatsViewModel>> GetAdminQuestionStatsAsync(
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminQuestionViewModel>> CreateAdminQuestionAsync(
        CreateAdminQuestionRequestModel request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminQuestionViewModel>> UpdateAdminQuestionAsync(
        Guid questionId,
        UpdateAdminQuestionRequestModel request,
        CancellationToken cancellationToken = default);

    Task<ApiResult> DeleteAdminQuestionAsync(
        Guid questionId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<ImportQuestionsResultViewModel>> ImportAdminQuestionsAsync(
        string rawJson,
        CancellationToken cancellationToken = default);

    Task<ApiResult<SampleSeedStatusViewModel>> GetSampleSeedStatusAsync(
        CancellationToken cancellationToken = default);

    Task<ApiResult<ImportSampleQuestionsResultViewModel>> ImportSampleQuestionsAsync(
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminUsersPageViewModel>> GetAdminUsersAsync(
        string? search = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminUsersPageViewModel>> SearchAdminUsersAsync(
        string? search = null,
        string? role = null,
        bool? verified = null,
        bool? locked = null,
        string? sortBy = "createdAt",
        string? sortDir = "desc",
        int skip = 0,
        int take = 20,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminUserViewModel>> UpdateAdminUserAsync(
        Guid userId,
        UpdateAdminUserRequestModel request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminUserViewModel>> UpdateAdminUserRoleAsync(
        Guid userId,
        string role,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminUserViewModel>> LockAdminUserAsync(
        Guid userId,
        int durationMinutes = 1440,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminUserViewModel>> UnlockAdminUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ApiResult> DeleteAdminUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<DonationSettingsViewModel>> GetPublicDonationSettingsAsync(
        CancellationToken cancellationToken = default);

    Task<ApiResult<DonationSettingsViewModel>> GetAdminDonationSettingsAsync(
        CancellationToken cancellationToken = default);

    Task<ApiResult<DonationSettingsViewModel>> UpdateAdminDonationSettingsAsync(
        UpdateDonationSettingsRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<QuestionCatalogViewModel>> GetQuestionCatalogAsync(
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminQuestionViewModel>> ContributeQuestionAsync(
        ContributeQuestionRequestModel request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<ImportQuestionsResultViewModel>> ContributeQuestionsJsonAsync(
        string rawJson,
        CancellationToken cancellationToken = default);

    Task<ApiResult<IReadOnlyList<AdminQuestionViewModel>>> GetMyContributedQuestionsAsync(
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<ApiResult<ContributorLeaderboardViewModel>> GetContributorLeaderboardAsync(
        int top = 50,
        CancellationToken cancellationToken = default);

    Task<ApiResult<DonationLeaderboardViewModel>> GetDonationLeaderboardAsync(
        int top = 50,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminDonationRecordsPageViewModel>> SearchAdminDonationRecordsAsync(
        string? search = null,
        string? sortBy = "amount",
        string? sortDir = "desc",
        int skip = 0,
        int take = 20,
        CancellationToken cancellationToken = default);

    Task<ApiResult<RecordDonationResultViewModel>> RecordAdminDonationAsync(
        RecordDonationRequestModel request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<DonationRecordViewModel>> UpdateAdminDonationRecordAsync(
        Guid recordId,
        UpdateDonationRecordRequestModel request,
        CancellationToken cancellationToken = default);

    Task<ApiResult> DeleteAdminDonationRecordAsync(
        Guid recordId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<UserFeedbackViewModel>> SubmitFeedbackAsync(
        SubmitFeedbackRequestModel request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<IReadOnlyList<UserFeedbackViewModel>>> GetMyFeedbacksAsync(
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AdminFeedbacksPageViewModel>> SearchAdminFeedbacksAsync(
        string? search = null,
        int? category = null,
        int? status = null,
        string? sortBy = "createdAt",
        string? sortDir = "desc",
        int skip = 0,
        int take = 20,
        CancellationToken cancellationToken = default);

    Task<ApiResult<UserFeedbackViewModel>> ResolveAdminFeedbackAsync(
        Guid feedbackId,
        ResolveFeedbackRequestModel request,
        CancellationToken cancellationToken = default);

    Task<ApiResult> DeleteAdminFeedbackAsync(
        Guid feedbackId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<VisitorStatsViewModel>> GetAdminVisitorStatsAsync(
        int days = 30,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AccessTracePageViewModel>> GetAdminAccessTracesAsync(
        string? search = null,
        string? ip = null,
        bool? authenticatedOnly = null,
        int days = 30,
        int page = 1,
        int pageSize = 25,
        CancellationToken cancellationToken = default);

    Task<ApiResult<IReadOnlyList<UserSessionViewModel>>> GetMySessionsAsync(
        CancellationToken cancellationToken = default);

    Task<ApiResult> RevokeMySessionAsync(
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<RevokeSessionsResponseViewModel>> RevokeOtherSessionsAsync(
        CancellationToken cancellationToken = default);

    Task<ApiResult<IReadOnlyList<UserSessionViewModel>>> GetAdminUserSessionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ApiResult> RevokeAdminUserSessionAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<RevokeSessionsResponseViewModel>> RevokeAdminAllUserSessionsAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AiUsagePolicyViewModel>> GetAdminAiUsagePolicyAsync(
        CancellationToken cancellationToken = default);

    Task<ApiResult<AiUsagePolicyViewModel>> UpdateAdminAiUsagePolicyAsync(
        UpdateAiUsagePolicyRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult<AiUsageSummaryViewModel>> GetAdminAiUsageSummaryAsync(
        DateTimeOffset? fromUtc = null,
        DateTimeOffset? toUtc = null,
        int top = 10,
        CancellationToken cancellationToken = default);

    Task<ApiResult<IReadOnlyList<AiUserLimitOverrideViewModel>>> ListAdminAiUserLimitOverridesAsync(
        CancellationToken cancellationToken = default);

    Task<ApiResult<AiUserLimitOverrideViewModel>> SetAdminAiUserLimitOverrideAsync(
        SetAiUserLimitOverrideRequest request,
        CancellationToken cancellationToken = default);

    Task<ApiResult> RemoveAdminAiUserLimitOverrideAsync(
        Guid userId,
        string feature,
        CancellationToken cancellationToken = default);

    Task<ApiResult<IReadOnlyList<DictationPackListItemViewModel>>> GetDictationPacksAsync(
        CancellationToken cancellationToken = default);

    Task<ApiResult<DictationPackDetailViewModel>> GetDictationPackDetailAsync(
        Guid packId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<DictationEvaluationResultViewModel>> SubmitDictationAttemptAsync(
        Guid itemId,
        string submittedText,
        CancellationToken cancellationToken = default);

    Task<ApiResult<IReadOnlyList<DictationPackListItemViewModel>>> GetAdminDictationPacksAsync(
        CancellationToken cancellationToken = default);

    Task<ApiResult<ImportDictationZipResultViewModel>> ImportDictationZipAsync(
        byte[] zipBytes,
        string fileName,
        string title,
        string contentLevel,
        string? description,
        bool isPublished = true,
        CancellationToken cancellationToken = default);

    Task<ApiResult> ToggleDictationPackVisibilityAsync(
        Guid packId,
        bool isPublished,
        CancellationToken cancellationToken = default);

    Task<ApiResult> DeleteDictationPackAsync(
        Guid packId,
        CancellationToken cancellationToken = default);

    Task<ApiResult<byte[]>> DownloadSampleDictationZipAsync(
        CancellationToken cancellationToken = default);
}
