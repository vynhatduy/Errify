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

    public OpenAiQuestionGenerator(
        HttpClient httpClient,
        IOptions<AiIntegrationOptions> options,
        ILogger<OpenAiQuestionGenerator> logger,
        IAiRuntimeSettingsProvider? runtimeSettingsProvider = null)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
        _runtimeSettingsProvider = runtimeSettingsProvider;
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

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint);
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        httpRequest.Content = JsonContent.Create(new
        {
            model,
            temperature = 0.2,
            response_format = new { type = "json_object" },
            messages = new[]
            {
                new { role = "system", content = QuestionGenerationPromptBuilder.BuildSystemPrompt() },
                new { role = "user", content = QuestionGenerationPromptBuilder.BuildUserPrompt(request) }
            }
        });

        using HttpResponseMessage response = await _httpClient
            .SendAsync(httpRequest, cancellationToken)
            .ConfigureAwait(false);

        response.EnsureSuccessStatusCode();

        string responseBody = await response.Content
            .ReadAsStringAsync(cancellationToken)
            .ConfigureAwait(false);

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
}
