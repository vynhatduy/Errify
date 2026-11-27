using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.AIIntegration.Domain.Entities;

public sealed class AiProviderConfiguration : AggregateRoot
{
    public static readonly Guid DefaultId = new("00000000-0000-0000-0000-00000000a101");

    private AiProviderConfiguration()
    {
    }

    private AiProviderConfiguration(
        Guid id,
        bool useRealAi,
        string provider,
        string baseUrl,
        string? encryptedApiKey,
        string? apiKeyHint,
        string chatModel,
        string ttsModel,
        string sttModel,
        string defaultVoice,
        DateTimeOffset updatedAtUtc,
        Guid? updatedByUserId)
        : base(id)
    {
        UseRealAi = useRealAi;
        Provider = provider;
        BaseUrl = baseUrl;
        EncryptedApiKey = encryptedApiKey;
        ApiKeyHint = apiKeyHint;
        ChatModel = chatModel;
        TtsModel = ttsModel;
        SttModel = sttModel;
        DefaultVoice = defaultVoice;
        UpdatedAtUtc = updatedAtUtc;
        UpdatedByUserId = updatedByUserId;
    }

    public bool UseRealAi { get; private set; }

    public string Provider { get; private set; } = "OpenAI";

    public string BaseUrl { get; private set; } = "https://api.openai.com/v1/";

    public string? EncryptedApiKey { get; private set; }

    public string? ApiKeyHint { get; private set; }

    public string ChatModel { get; private set; } = "gpt-4o-mini";

    public string TtsModel { get; private set; } = "tts-1";

    public string SttModel { get; private set; } = "whisper-1";

    public string DefaultVoice { get; private set; } = "alloy";

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public Guid? UpdatedByUserId { get; private set; }

    public static AiProviderConfiguration CreateDefault(
        bool useRealAi,
        string provider,
        string baseUrl,
        string? encryptedApiKey,
        string? apiKeyHint,
        string chatModel,
        string ttsModel,
        string sttModel,
        string defaultVoice,
        DateTimeOffset updatedAtUtc,
        Guid? updatedByUserId = null)
    {
        return new AiProviderConfiguration(
            DefaultId,
            useRealAi,
            RequireNonEmpty(provider, "Provider", 64),
            NormalizeAndValidateBaseUrl(baseUrl),
            NormalizeOptionalSecret(encryptedApiKey),
            NormalizeOptionalHint(apiKeyHint),
            RequireNonEmpty(chatModel, "ChatModel", 128),
            RequireNonEmpty(ttsModel, "TtsModel", 128),
            RequireNonEmpty(sttModel, "SttModel", 128),
            RequireNonEmpty(defaultVoice, "DefaultVoice", 64),
            updatedAtUtc,
            updatedByUserId);
    }

    public void Update(
        bool useRealAi,
        string provider,
        string baseUrl,
        string? encryptedApiKey,
        string? apiKeyHint,
        string chatModel,
        string ttsModel,
        string sttModel,
        string defaultVoice,
        DateTimeOffset updatedAtUtc,
        Guid? updatedByUserId)
    {
        UseRealAi = useRealAi;
        Provider = RequireNonEmpty(provider, "Provider", 64);
        BaseUrl = NormalizeAndValidateBaseUrl(baseUrl);
        EncryptedApiKey = NormalizeOptionalSecret(encryptedApiKey);
        ApiKeyHint = NormalizeOptionalHint(apiKeyHint);
        ChatModel = RequireNonEmpty(chatModel, "ChatModel", 128);
        TtsModel = RequireNonEmpty(ttsModel, "TtsModel", 128);
        SttModel = RequireNonEmpty(sttModel, "SttModel", 128);
        DefaultVoice = RequireNonEmpty(defaultVoice, "DefaultVoice", 64);
        UpdatedAtUtc = updatedAtUtc;
        UpdatedByUserId = updatedByUserId;
    }

    public static string NormalizeAndValidateBaseUrl(string? baseUrl)
    {
        string trimmed = (baseUrl ?? string.Empty).Trim();
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) ||
            (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
             !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase)))
        {
            throw new DomainException(
                "AiIntegration.InvalidBaseUrl",
                "BaseUrl must be a valid absolute http:// or https:// URI.");
        }

        string normalized = uri.AbsoluteUri.TrimEnd('/') + "/";
        if (normalized.Length > 512)
        {
            throw new DomainException(
                "AiIntegration.InvalidBaseUrl",
                "BaseUrl exceeds the maximum allowed length of 512 characters.");
        }

        return normalized;
    }

    private static string RequireNonEmpty(string? value, string fieldName, int maxLength)
    {
        string trimmed = (value ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            throw new DomainException(
                $"AiIntegration.Invalid{fieldName}",
                $"{fieldName} cannot be empty.");
        }

        if (trimmed.Length > maxLength)
        {
            throw new DomainException(
                $"AiIntegration.Invalid{fieldName}",
                $"{fieldName} exceeds maximum length of {maxLength} characters.");
        }

        return trimmed;
    }

    private static string? NormalizeOptionalSecret(string? value)
    {
        return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }

    private static string? NormalizeOptionalHint(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        string trimmed = value.Trim();
        return trimmed.Length <= 32 ? trimmed : trimmed[^32..];
    }
}
