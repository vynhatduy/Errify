using System.Net.Http.Headers;
using System.Net.Http.Json;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Errify.QuestionBank.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class OpenAiQuestionGenerator : IAiQuestionGeneratorContract
{
    private readonly HttpClient _httpClient;
    private readonly AiIntegrationOptions _options;
    private readonly ILogger<OpenAiQuestionGenerator> _logger;
    private readonly IAiRuntimeSettingsProvider? _runtimeSettingsProvider;
    private readonly IAiUsageCapture? _usageCapture;

    public OpenAiQuestionGenerator(
        HttpClient httpClient,
        IOptions<AiIntegrationOptions> options,
        ILogger<OpenAiQuestionGenerator> logger,
        IAiRuntimeSettingsProvider? runtimeSettingsProvider = null,
        IAiUsageCapture? usageCapture = null)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
        _runtimeSettingsProvider = runtimeSettingsProvider;
        _usageCapture = usageCapture;
    }

    public string ProviderName
    {
        get
        {
            string? provider = _runtimeSettingsProvider?.GetCurrentSnapshot().Provider ?? _options.Provider;
            return string.IsNullOrWhiteSpace(provider) ? "OpenAI" : provider.Trim();
        }
    }

    public async Task<IReadOnlyList<AiGeneratedQuestionContract>> GenerateAsync(
        AiQuestionGenerationContractRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        EffectiveAiSettings? effective = _runtimeSettingsProvider is not null
            ? await _runtimeSettingsProvider.GetEffectiveSettingsAsync(cancellationToken).ConfigureAwait(false)
            : null;

        string apiKey = effective?.ApiKey ?? _options.ApiKey;
        string model = effective?.ChatModel ?? _options.Model;
        string baseUrl = effective?.BaseUrl ?? _options.BaseUrl;

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(
                "AiOptions:ApiKey is not configured. Supply it in Admin AI Settings or via AiOptions__ApiKey.");
        }

        Uri endpoint = Uri.TryCreate(baseUrl?.TrimEnd('/') + "/", UriKind.Absolute, out Uri? baseUri)
            ? new Uri(baseUri, "chat/completions")
            : new Uri("chat/completions", UriKind.Relative);

        var chatOptions = new OpenAiChatRequestOptions(
            Model: model,
            Messages:
            [
                new { role = "system", content = QuestionGenerationPromptBuilder.BuildSystemPrompt() },
                new { role = "user", content = QuestionGenerationPromptBuilder.BuildUserPrompt(request) }
            ],
            Temperature: 0.2,
            JsonObjectResponseFormat: true);

        using OpenAiChatSendResult sendResult = await OpenAiChatRequestBuilder
            .SendWithCompatibilityFallbackAsync(
                _httpClient,
                endpoint,
                apiKey,
                chatOptions,
                HttpCompletionOption.ResponseContentRead,
                cancellationToken)
            .ConfigureAwait(false);

        HttpResponseMessage response = sendResult.Response;
        response.EnsureSuccessStatusCode();

        string responseBody = await response.Content
            .ReadAsStringAsync(cancellationToken)
            .ConfigureAwait(false);

        TryReportUsage(responseBody);

        if (LlmQuestionJsonParser.TryParse(responseBody, request, out IReadOnlyList<AiGeneratedQuestionContract> parsed))
        {
            return parsed;
        }

        _logger.LogWarning(
            "LLM provider {Provider} returned invalid structured JSON for pattern {PatternCode}; using deterministic fallback drafts.",
            ProviderName,
            request.ErrorPatternCode);

        return LlmQuestionJsonParser.BuildFallbackDrafts(request);
    }

    private void TryReportUsage(string responseBody)
    {
        if (_usageCapture is null)
        {
            return;
        }

        try
        {
            using System.Text.Json.JsonDocument doc = System.Text.Json.JsonDocument.Parse(responseBody);
            if (doc.RootElement.TryGetProperty("usage", out System.Text.Json.JsonElement usage) &&
                usage.TryGetProperty("prompt_tokens", out System.Text.Json.JsonElement prompt) &&
                usage.TryGetProperty("completion_tokens", out System.Text.Json.JsonElement completion) &&
                prompt.TryGetInt64(out long input) &&
                completion.TryGetInt64(out long output))
            {
                _usageCapture.Report(input, output);
            }
        }
        catch (System.Text.Json.JsonException)
        {
            // Phản hồi không có usage hợp lệ: lớp đo đếm sẽ dùng giá trị ước lượng.
        }
    }
}
