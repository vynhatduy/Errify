using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class OpenAiProviderDiagnosticClient : IAiProviderDiagnosticClient
{
    private readonly HttpClient _httpClient;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OpenAiProviderDiagnosticClient> _logger;

    public OpenAiProviderDiagnosticClient(
        HttpClient httpClient,
        TimeProvider timeProvider,
        ILogger<OpenAiProviderDiagnosticClient> logger)
    {
        _httpClient = httpClient;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    public async Task<AiConnectionTestResultDto> TestConnectionAsync(
        string provider,
        string baseUrl,
        string apiKey,
        string model,
        CancellationToken cancellationToken = default)
    {
        AiPlaygroundResultDto result = await RunPlaygroundAsync(
                provider,
                baseUrl,
                apiKey,
                model,
                "You are a connectivity check endpoint. Reply briefly with OK.",
                "Reply with OK.",
                cancellationToken)
            .ConfigureAwait(false);

        return new AiConnectionTestResultDto(
            result.IsSuccess,
            result.Provider,
            result.Model,
            result.LatencyMs,
            result.Reply,
            result.ErrorMessage);
    }

    public async Task<AiProviderModelsResultDto> ListModelsAsync(
        string provider,
        string baseUrl,
        string apiKey,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> presetModels = GetPresetModels(provider);

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return new AiProviderModelsResultDto(
                provider,
                presetModels,
                FromProviderApi: false,
                Note: "Hiển thị danh sách model gợi ý (chưa nhập API Key để truy vấn trực tiếp từ provider).");
        }

        try
        {
            Uri modelsUri = BuildEndpointUri(baseUrl, "models");
            using var request = new HttpRequestMessage(HttpMethod.Get, modelsUri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());

            using HttpResponseMessage response = await _httpClient
                .SendAsync(request, cancellationToken)
                .ConfigureAwait(false);

            if (!response.IsSuccessStatusCode)
            {
                string detail = await ReadSafeErrorDetailAsync(response, cancellationToken).ConfigureAwait(false);
                return new AiProviderModelsResultDto(
                    provider,
                    presetModels,
                    FromProviderApi: false,
                    Note: $"Provider trả HTTP {(int)response.StatusCode} ({detail}); hiển thị danh sách model gợi ý.");
            }

            string json = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            List<string> discovered = ParseModelIds(json);
            if (discovered.Count == 0)
            {
                return new AiProviderModelsResultDto(
                    provider,
                    presetModels,
                    FromProviderApi: false,
                    Note: "Provider không trả danh sách model; hiển thị danh sách model gợi ý.");
            }

            return new AiProviderModelsResultDto(
                provider,
                discovered,
                FromProviderApi: true,
                Note: $"Đã tải {discovered.Count} model trực tiếp từ {provider}.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or UriFormatException)
        {
            _logger.LogWarning(ex, "Could not fetch model list from provider {Provider}; returning presets.", provider);
            return new AiProviderModelsResultDto(
                provider,
                presetModels,
                FromProviderApi: false,
                Note: $"Không kết nối được API danh sách model ({ex.Message}); hiển thị danh sách model gợi ý.");
        }
    }

    public async Task<AiPlaygroundResultDto> RunPlaygroundAsync(
        string provider,
        string baseUrl,
        string apiKey,
        string model,
        string? systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default)
    {
        long startedTimestamp = _timeProvider.GetTimestamp();

        try
        {
            Uri chatUri = BuildEndpointUri(baseUrl, "chat/completions");
            using var request = new HttpRequestMessage(HttpMethod.Post, chatUri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());

            var messages = new List<object>();
            if (!string.IsNullOrWhiteSpace(systemPrompt))
            {
                messages.Add(new { role = "system", content = systemPrompt.Trim() });
            }

            messages.Add(new { role = "user", content = userPrompt.Trim() });

            request.Content = JsonContent.Create(new
            {
                model = model.Trim(),
                temperature = 0.3,
                max_tokens = 512,
                messages
            });

            using HttpResponseMessage response = await _httpClient
                .SendAsync(request, cancellationToken)
                .ConfigureAwait(false);

            long latencyMs = (long)_timeProvider.GetElapsedTime(startedTimestamp).TotalMilliseconds;

            if (!response.IsSuccessStatusCode)
            {
                string detail = await ReadSafeErrorDetailAsync(response, cancellationToken).ConfigureAwait(false);
                return new AiPlaygroundResultDto(
                    false,
                    provider,
                    model,
                    latencyMs,
                    null,
                    $"HTTP {(int)response.StatusCode}: {detail}");
            }

            string responseJson = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            string? reply = ExtractAssistantContent(responseJson);

            return new AiPlaygroundResultDto(
                true,
                provider,
                model,
                latencyMs,
                string.IsNullOrWhiteSpace(reply) ? "(Model trả về phản hồi rỗng)" : reply.Trim(),
                null);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or UriFormatException)
        {
            long latencyMs = (long)_timeProvider.GetElapsedTime(startedTimestamp).TotalMilliseconds;
            _logger.LogWarning(ex, "AI diagnostic call failed for provider {Provider} model {Model}.", provider, model);

            return new AiPlaygroundResultDto(
                false,
                provider,
                model,
                latencyMs,
                null,
                ex.Message);
        }
    }

    private static Uri BuildEndpointUri(string baseUrl, string relativePath)
    {
        string normalized = AiProviderConfiguration.NormalizeAndValidateBaseUrl(baseUrl);
        return new Uri(new Uri(normalized, UriKind.Absolute), relativePath);
    }

    private static List<string> ParseModelIds(string json)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        using JsonDocument doc = JsonDocument.Parse(json);

        if (doc.RootElement.TryGetProperty("data", out JsonElement dataElement) &&
            dataElement.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in dataElement.EnumerateArray())
            {
                if (item.TryGetProperty("id", out JsonElement idElement) &&
                    idElement.ValueKind == JsonValueKind.String)
                {
                    string? rawId = idElement.GetString()?.Trim();
                    if (!string.IsNullOrWhiteSpace(rawId))
                    {
                        if (rawId.StartsWith("models/", StringComparison.OrdinalIgnoreCase))
                        {
                            rawId = rawId["models/".Length..];
                        }

                        ids.Add(rawId);
                    }
                }
            }
        }

        return ids.OrderBy(static id => id, StringComparer.OrdinalIgnoreCase)
            .Take(80)
            .ToList();
    }

    private static string? ExtractAssistantContent(string json)
    {
        using JsonDocument doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("choices", out JsonElement choices) &&
            choices.ValueKind == JsonValueKind.Array &&
            choices.GetArrayLength() > 0 &&
            choices[0].TryGetProperty("message", out JsonElement message) &&
            message.TryGetProperty("content", out JsonElement content) &&
            content.ValueKind == JsonValueKind.String)
        {
            return content.GetString();
        }

        return null;
    }

    private static async Task<string> ReadSafeErrorDetailAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            string body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(body))
            {
                return response.ReasonPhrase ?? "Unknown error";
            }

            try
            {
                using JsonDocument doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("error", out JsonElement err) &&
                    err.TryGetProperty("message", out JsonElement msg) &&
                    msg.ValueKind == JsonValueKind.String)
                {
                    return Truncate(msg.GetString() ?? body, 240);
                }
            }
            catch (JsonException)
            {
                // Ignore non-JSON error payloads.
            }

            return Truncate(body, 240);
        }
        catch
        {
            return response.ReasonPhrase ?? "Unknown error";
        }
    }

    private static string Truncate(string value, int maxLength)
    {
        string trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength] + "...";
    }

    private static IReadOnlyList<string> GetPresetModels(string provider)
    {
        return provider.Trim().ToUpperInvariant() switch
        {
            "GEMINI" or "GOOGLE GEMINI" => ["gemini-2.5-flash", "gemini-2.5-pro", "gemini-2.0-flash"],
            "OPENROUTER" => ["openai/gpt-4o-mini", "google/gemini-2.5-flash", "anthropic/claude-3.5-sonnet", "meta-llama/llama-3.3-70b-instruct"],
            "GROQ" => ["llama-3.3-70b-versatile", "llama-3.1-8b-instant", "mixtral-8x7b-32768"],
            "DEEPSEEK" => ["deepseek-chat", "deepseek-reasoner"],
            "CUSTOM" => ["gpt-4o-mini", "llama3.2", "qwen2.5:14b"],
            _ => ["gpt-4o-mini", "gpt-4o", "gpt-4.1-mini", "gpt-4.1"]
        };
    }
}
