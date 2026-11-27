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
    IReadOnlyList<string> ErrorPatternCodes);

public sealed record GenerateQuestionsRequestModel(
    string ErrorPatternCode,
    int ContentLevel,
    int Count,
    string? Topic,
    bool Persist);

public sealed record GenerateQuestionsResultViewModel(
    string Provider,
    bool Persisted,
    IReadOnlyList<AdminQuestionViewModel> Questions);
