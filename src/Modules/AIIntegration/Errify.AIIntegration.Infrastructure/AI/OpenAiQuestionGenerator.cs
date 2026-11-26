using System.Net.Http.Headers;
using System.Net.Http.Json;
using Errify.QuestionBank.Contracts;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class OpenAiQuestionGenerator : IAiQuestionGeneratorContract
{
    private readonly HttpClient _httpClient;
    private readonly AiIntegrationOptions _options;
    private readonly ILogger<OpenAiQuestionGenerator> _logger;

    public OpenAiQuestionGenerator(
        HttpClient httpClient,
        IOptions<AiIntegrationOptions> options,
        ILogger<OpenAiQuestionGenerator> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public string ProviderName => string.IsNullOrWhiteSpace(_options.Provider)
        ? "OpenAI"
        : _options.Provider.Trim();

    public async Task<IReadOnlyList<AiGeneratedQuestionContract>> GenerateAsync(
        AiQuestionGenerationContractRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new InvalidOperationException(
                "AiOptions:ApiKey is not configured. Supply it via environment variable AiOptions__ApiKey or User Secrets.");
        }

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "chat/completions");
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey.Trim());
        httpRequest.Content = JsonContent.Create(new
        {
            model = _options.Model,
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
