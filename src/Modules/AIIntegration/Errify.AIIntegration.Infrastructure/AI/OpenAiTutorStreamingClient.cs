using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class OpenAiTutorStreamingClient : IAiTutorStreamingClient
{
    private const string SseDataPrefix = "data:";

    private readonly HttpClient _httpClient;
    private readonly AiIntegrationOptions _options;
    private readonly ILogger<OpenAiTutorStreamingClient> _logger;
    private readonly IAiRuntimeSettingsProvider? _runtimeSettingsProvider;
    private readonly IAiUsageCapture? _usageCapture;

    public OpenAiTutorStreamingClient(
        HttpClient httpClient,
        IOptions<AiIntegrationOptions> options,
        ILogger<OpenAiTutorStreamingClient> logger,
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

    public IAsyncEnumerable<string> StreamChatAsync(
        string systemPrompt,
        string userMessage,
        CancellationToken cancellationToken = default) =>
        StreamChatAsync(systemPrompt, userMessage, history: null, cancellationToken);

    public async IAsyncEnumerable<string> StreamChatAsync(
        string systemPrompt,
        string userMessage,
        IReadOnlyList<TutorChatTurn>? history,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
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

        List<object> messages = BuildMessages(systemPrompt, userMessage, history);

        var chatOptions = new OpenAiChatRequestOptions(
            Model: model,
            Messages: messages,
            MaxTokens: 1024,
            Temperature: 0.4,
            Stream: true,
            IncludeUsageInStream: true);

        using OpenAiChatSendResult sendResult = await SendWithTransientRetryAsync(
            endpoint,
            apiKey,
            chatOptions,
            cancellationToken).ConfigureAwait(false);

        HttpResponseMessage response = sendResult.Response;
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

    private async Task<OpenAiChatSendResult> SendWithTransientRetryAsync(
        Uri endpoint,
        string apiKey,
        OpenAiChatRequestOptions chatOptions,
        CancellationToken cancellationToken)
    {
        for (int attempt = 0; attempt < 2; attempt++)
        {
            try
            {
                OpenAiChatSendResult result = await OpenAiChatRequestBuilder
                    .SendWithCompatibilityFallbackAsync(
                        _httpClient,
                        endpoint,
                        apiKey,
                        chatOptions,
                        HttpCompletionOption.ResponseHeadersRead,
                        cancellationToken)
                    .ConfigureAwait(false);

                int status = (int)result.Response.StatusCode;
                if (attempt == 0 && (status >= 500 || status == 408))
                {
                    result.Dispose();
                    await Task.Delay(TimeSpan.FromMilliseconds(400), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                return result;
            }
            catch (HttpRequestException) when (attempt == 0 && !cancellationToken.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(400), cancellationToken).ConfigureAwait(false);
            }
        }

        return await OpenAiChatRequestBuilder
            .SendWithCompatibilityFallbackAsync(
                _httpClient,
                endpoint,
                apiKey,
                chatOptions,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken)
            .ConfigureAwait(false);
    }

    private static List<object> BuildMessages(
        string systemPrompt,
        string userMessage,
        IReadOnlyList<TutorChatTurn>? history)
    {
        var messages = new List<object>
        {
            new { role = "system", content = systemPrompt }
        };

        if (history is { Count: > 0 })
        {
            const int maxHistoryTurns = 16;
            int start = Math.Max(0, history.Count - maxHistoryTurns);
            for (int i = start; i < history.Count; i++)
            {
                TutorChatTurn turn = history[i];
                if (string.IsNullOrWhiteSpace(turn.Content))
                {
                    continue;
                }

                string role = string.Equals(turn.Role, "assistant", StringComparison.OrdinalIgnoreCase)
                    ? "assistant"
                    : "user";

                string content = turn.Content.Trim();
                if (content.Length > 2000)
                {
                    content = content[..2000];
                }

                messages.Add(new { role, content });
            }
        }

        messages.Add(new { role = "user", content = userMessage });
        return messages;
    }

    private bool TryExtractDeltaContent(string jsonPayload, out string? content)
    {
        content = null;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(jsonPayload);
            if (_usageCapture is not null &&
                doc.RootElement.TryGetProperty("usage", out JsonElement usage) &&
                usage.ValueKind == JsonValueKind.Object &&
                usage.TryGetProperty("prompt_tokens", out JsonElement promptTokens) &&
                usage.TryGetProperty("completion_tokens", out JsonElement completionTokens) &&
                promptTokens.TryGetInt64(out long inputTokens) &&
                completionTokens.TryGetInt64(out long outputTokens))
            {
                _usageCapture.Report(inputTokens, outputTokens);
            }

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
