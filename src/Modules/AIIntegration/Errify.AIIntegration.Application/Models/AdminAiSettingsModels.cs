namespace Errify.AIIntegration.Application.Models;

public sealed record EffectiveAiSettings(
    bool UseRealAi,
    string Provider,
    string BaseUrl,
    string ApiKey,
    string ChatModel,
    string TtsModel,
    string SttModel,
    string DefaultVoice,
    string Source,
    DateTimeOffset? UpdatedAtUtc);

public sealed record AdminAiSettingsDto(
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

public sealed record AiConnectionTestResultDto(
    bool IsSuccess,
    string Provider,
    string Model,
    long LatencyMs,
    string? SampleReply,
    string? ErrorMessage);

public sealed record AiProviderModelsResultDto(
    string Provider,
    IReadOnlyList<string> Models,
    bool FromProviderApi,
    string? Note);

public sealed record AiPlaygroundResultDto(
    bool IsSuccess,
    string Provider,
    string Model,
    long LatencyMs,
    string? Reply,
    string? ErrorMessage);

public sealed record AiTtsTestResultDto(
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
