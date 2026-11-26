using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Errify.AIIntegration.Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class OpenAiTutorStreamingClient : IAiTutorStreamingClient
{
    private const string SseDataPrefix = "data:";

    private readonly HttpClient _httpClient;
    private readonly AiIntegrationOptions _options;
    private readonly ILogger<OpenAiTutorStreamingClient> _logger;

    public OpenAiTutorStreamingClient(
        HttpClient httpClient,
        IOptions<AiIntegrationOptions> options,
        ILogger<OpenAiTutorStreamingClient> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;
    }

    public string ProviderName => string.IsNullOrWhiteSpace(_options.Provider)
        ? "OpenAI"
        : _options.Provider.Trim();

    public async IAsyncEnumerable<string> StreamChatAsync(
        string systemPrompt,
        string userMessage,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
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
            stream = true,
            temperature = 0.4,
            messages = new[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userMessage }
            }
        });

        using HttpResponseMessage response = await _httpClient
            .SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
            .ConfigureAwait(false);

        response.EnsureSuccessStatusCode();

        await using Stream stream = await response.Content
            .ReadAsStreamAsync(cancellationToken)
            .ConfigureAwait(false);
        using var reader = new StreamReader(stream);

        while (!reader.EndOfStream && !cancellationToken.IsCancellationRequested)
        {
            string? line = await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(line) ||
                !line.StartsWith(SseDataPrefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string payload = line[SseDataPrefix.Length..].Trim();
            if (string.Equals(payload, "[DONE]", StringComparison.Ordinal))
            {
                yield break;
            }

            if (TryExtractDeltaContent(payload, out string? chunk) && !string.IsNullOrEmpty(chunk))
            {
                yield return chunk;
            }
        }
    }

    private bool TryExtractDeltaContent(string jsonPayload, out string? content)
    {
        content = null;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(jsonPayload);
            if (doc.RootElement.TryGetProperty("choices", out JsonElement choices) &&
                choices.ValueKind == JsonValueKind.Array &&
                choices.GetArrayLength() > 0 &&
                choices[0].TryGetProperty("delta", out JsonElement delta) &&
                delta.TryGetProperty("content", out JsonElement contentElement) &&
                contentElement.ValueKind == JsonValueKind.String)
            {
                content = contentElement.GetString();
                return true;
            }
        }
        catch (JsonException ex)
        {
            _logger.LogDebug(ex, "Skipped malformed SSE chunk from LLM provider {Provider}.", ProviderName);
        }

        return false;
    }
}
