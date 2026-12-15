namespace Errify.Web.Models;

public sealed record BffAuthResponse(
    bool Ok,
    int StatusCode,
    AuthUserResponse? User,
    ApiProblemDetails? Problem);

public sealed record AdminAiSettingsViewModel(
    bool UseRealAi,
    string Provider,
    string BaseUrl,
    bool HasApiKey,
    string? MaskedApiKey,
    string ChatModel,
    string TtsModel,
    string SttModel,
    string DefaultVoice,
    string Source,
    DateTimeOffset? UpdatedAtUtc);

public sealed record UpdateAdminAiSettingsRequest(
    bool UseRealAi,
    string Provider,
    string BaseUrl,
    string? NewApiKey,
    bool ClearApiKey,
    string ChatModel,
    string TtsModel,
    string SttModel,
    string DefaultVoice);

public sealed record AiConnectionTestResultViewModel(
    bool IsSuccess,
    string Provider,
    string Model,
    long LatencyMs,
    string? SampleReply,
    string? ErrorMessage);

public sealed record AiProviderModelsResultViewModel(
    string Provider,
    IReadOnlyList<string> Models,
    bool FromProviderApi,
    string? Note);

public sealed record AiPlaygroundResultViewModel(
    bool IsSuccess,
    string Provider,
    string Model,
    long LatencyMs,
    string? Reply,
    string? ErrorMessage);

public sealed record AiTtsTestResultViewModel(
    bool IsSuccess,
    string Mode,
    string Provider,
    string Model,
    string Voice,
    long LatencyMs,
    string? ContentType,
    int AudioBytesLength,
    string? AudioBase64,
    string? ErrorMessage);

public sealed record AdminAnswerOptionViewModel(
    Guid Id,
    string Text,
    bool IsCorrect,
    int DisplayOrder);

public sealed record AdminQuestionViewModel(
    Guid Id,
    string Content,
    int ContentLevel,
    string ExplanationVi,
    int Source,
    IReadOnlyList<AdminAnswerOptionViewModel> AnswerOptions,
    IReadOnlyList<string> ErrorPatternCodes,
    string? ExternalKey = null,
    DateTimeOffset CreatedAtUtc = default,
    DateTimeOffset UpdatedAtUtc = default,
    int ApprovalStatus = 2,
    Guid? ContributedByUserId = null,
    string? ContributedByName = null,
    Guid? ReviewedByUserId = null,
    DateTimeOffset? ReviewedAtUtc = null,
    string? RejectionReason = null);

public sealed record AdminQuestionsPageViewModel(
    IReadOnlyList<AdminQuestionViewModel> Items,
    int TotalCount,
    int FilteredCount);

public sealed record UpdateAdminQuestionRequestModel(
    string Content,
    int ContentLevel,
    string ExplanationVi,
    IReadOnlyList<CreateQuestionOptionInput> AnswerOptions,
    IReadOnlyList<string> ErrorPatternCodes);

public sealed record GenerateQuestionsRequestModel(
    string ErrorPatternCode,
    int ContentLevel,
    int Count,
    string? Topic,
    bool Persist,
    IReadOnlyList<string>? ErrorPatternCodes = null);

public sealed record GenerateQuestionsResultViewModel(
    string Provider,
    bool Persisted,
    IReadOnlyList<AdminQuestionViewModel> Questions);

public sealed record AdminUserViewModel(
    Guid Id,
    string Email,
    string Role,
    bool IsEmailVerified,
    int FailedLoginAttempts,
    bool IsLockedOut,
    DateTimeOffset? LockoutEndUtc,
    DateTimeOffset CreatedAtUtc);

public sealed record AdminUsersPageViewModel(
    IReadOnlyList<AdminUserViewModel> Users,
    int TotalCount,
    int AdminCount,
    int VerifiedCount,
    int LockedOutCount,
    int FilteredCount = 0);

public sealed record UpdateAdminUserRequestModel(
    string Role,
    bool IsEmailVerified,
    string? LockAction = "keep",
    int? LockDurationMinutes = null);

public sealed record AdminQuestionStatsViewModel(
    int TotalQuestions,
    int ManualCount,
    int JsonImportCount,
    int AiGeneratedCount,
    IReadOnlyDictionary<string, int> ByLevel,
    int UserContributedCount = 0,
    int PendingApprovalCount = 0,
    int SampleSeedCount = 0);

public sealed record SampleSeedStatusViewModel(
    bool IsImported,
    DateTimeOffset? ImportedAtUtc,
    string? ImportedByEmail,
    int QuestionCount,
    int AvailableCount);

public sealed record ImportSampleQuestionsResultViewModel(
    int CreatedCount,
    int SkippedCount,
    DateTimeOffset ImportedAtUtc);

public sealed record CreateQuestionOptionInput(
    string Text,
    bool IsCorrect);

public sealed record CreateAdminQuestionRequestModel(
    string Content,
    int ContentLevel,
    string ExplanationVi,
    IReadOnlyList<CreateQuestionOptionInput> AnswerOptions,
    IReadOnlyList<string> ErrorPatternCodes,
    string? ExternalKey = null);

public sealed record ImportQuestionsResultViewModel(
    int CreatedCount,
    int UpdatedCount,
    IReadOnlyList<AdminQuestionViewModel> Questions);

public sealed record DonationSettingsViewModel(
    bool IsEnabled,
    string BankName,
    string AccountNumber,
    string AccountHolder,
    string QrImageUrl,
    string Message,
    DateTimeOffset? UpdatedAtUtc);

public sealed record UpdateDonationSettingsRequest(
    bool IsEnabled,
    string BankName,
    string AccountNumber,
    string? AccountHolder,
    string? QrImageUrl,
    string? Message);

public sealed record DailyVisitorStatViewModel(
    DateOnly Day,
    int Visitors,
    int PageViews,
    int AuthenticatedVisitors);

public sealed record VisitorStatsViewModel(
    int Days,
    int TodayVisitors,
    int TodayPageViews,
    int Last7DaysVisitors,
    int RangeVisitors,
    int RangePageViews,
    int RangeAuthenticatedVisitors,
    IReadOnlyList<DailyVisitorStatViewModel> Daily);

public sealed record AiUsagePolicyViewModel(
    decimal ChatInputPricePerMillionUsd,
    decimal ChatOutputPricePerMillionUsd,
    decimal TtsPricePerMillionCharsUsd,
    decimal SttPricePerMinuteUsd,
    decimal MonthlyBudgetUsd,
    string BudgetEnforcement,
    bool AdminsExempt,
    int TutorMaxCalls,
    int TutorWindowMinutes,
    int TtsMaxCalls,
    int TtsWindowMinutes,
    int SttMaxCalls,
    int SttWindowMinutes,
    DateTimeOffset? UpdatedAtUtc);

public sealed record UpdateAiUsagePolicyRequest(
    decimal ChatInputPricePerMillionUsd,
    decimal ChatOutputPricePerMillionUsd,
    decimal TtsPricePerMillionCharsUsd,
    decimal SttPricePerMinuteUsd,
    decimal MonthlyBudgetUsd,
    string BudgetEnforcement,
    bool AdminsExempt,
    int TutorMaxCalls,
    int TutorWindowMinutes,
    int TtsMaxCalls,
    int TtsWindowMinutes,
    int SttMaxCalls,
    int SttWindowMinutes);

public sealed record AiFeatureUsageViewModel(
    string Feature,
    long Calls,
    long InputTokens,
    long OutputTokens,
    decimal CostUsd);

public sealed record AiUserUsageViewModel(
    Guid? UserId,
    string? Email,
    long Calls,
    decimal CostUsd);

public sealed record AiUsageSummaryViewModel(
    DateTimeOffset FromUtc,
    DateTimeOffset ToUtc,
    long TotalCalls,
    decimal TotalCostUsd,
    decimal TodayCostUsd,
    decimal MonthCostUsd,
    decimal MonthlyBudgetUsd,
    string BudgetEnforcement,
    IReadOnlyList<AiFeatureUsageViewModel> ByFeature,
    IReadOnlyList<AiUserUsageViewModel> TopUsers);

public sealed record AiUserLimitOverrideViewModel(
    Guid UserId,
    string? Email,
    string Feature,
    int MaxCalls,
    int WindowMinutes,
    DateTimeOffset UpdatedAtUtc);

public sealed record SetAiUserLimitOverrideRequest(
    string Email,
    string Feature,
    int MaxCalls,
    int WindowMinutes);

public sealed record AccessTraceItemViewModel(
    Guid Id,
    Guid VisitorId,
    Guid? UserId,
    string? UserEmail,
    bool IsAuthenticated,
    string? IpAddress,
    string? UserAgent,
    string Browser,
    string OperatingSystem,
    string DeviceType,
    string Path,
    DateTimeOffset OccurredAtUtc);

public sealed record AccessTracePageViewModel(
    IReadOnlyList<AccessTraceItemViewModel> Items,
    int TotalCount,
    int Page,
    int PageSize);
