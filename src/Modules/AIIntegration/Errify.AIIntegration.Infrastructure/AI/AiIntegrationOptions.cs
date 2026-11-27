namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class AiIntegrationOptions
{
    public const string SectionName = "AiOptions";

    public bool UseRealAi { get; set; }

    public string Provider { get; set; } = "OpenAI";

    public string ApiKey { get; set; } = string.Empty;

    public string EncryptionKey { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = "https://api.openai.com/v1/";

    public string Model { get; set; } = "gpt-4o-mini";

    public string TtsModel { get; set; } = "tts-1";

    public string SttModel { get; set; } = "whisper-1";

    public string DefaultVoice { get; set; } = "alloy";

    public int AudioCacheTtlDays { get; set; } = 30;

    public int TimeoutSeconds { get; set; } = 30;

    public int MaxRetries { get; set; } = 3;

    public int RetryBaseDelayMs { get; set; } = 200;

    public double CircuitBreakerFailureRatio { get; set; } = 0.5;

    public int CircuitBreakerMinimumThroughput { get; set; } = 5;

    public int CircuitBreakerBreakSeconds { get; set; } = 30;
}
