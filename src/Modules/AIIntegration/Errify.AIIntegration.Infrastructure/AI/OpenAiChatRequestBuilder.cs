using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Errify.AIIntegration.Infrastructure.AI;

internal sealed record OpenAiChatRequestOptions(
    string Model,
    IReadOnlyList<object> Messages,
    int? MaxTokens = null,
    double? Temperature = null,
    bool Stream = false,
    bool IncludeUsageInStream = false,
    bool JsonObjectResponseFormat = false);

internal sealed record OpenAiChatSendResult(
    HttpResponseMessage Response,
    string? ErrorBody) : IDisposable
{
    public void Dispose() => Response.Dispose();
}

internal static class OpenAiChatRequestBuilder
{
    private const int MaxCompatibilityRetries = 2;

    private readonly record struct CachedCapability(
        bool UseMaxCompletionTokens,
        bool OmitTemperature,
        bool OmitStreamOptions,
        bool OmitReasoningEffort);

    private static readonly ConcurrentDictionary<string, CachedCapability> CapabilityCache = new(StringComparer.OrdinalIgnoreCase);

    public static bool UsesMaxCompletionTokensByDefault(string? model)
    {
        string normalized = NormalizeModelName(model);
        if (string.IsNullOrEmpty(normalized))
        {
            return false;
        }

        if (normalized.StartsWith("o1", StringComparison.Ordinal) ||
            normalized.StartsWith("o3", StringComparison.Ordinal) ||
            normalized.StartsWith("o4", StringComparison.Ordinal))
        {
            return normalized.Length == 2 || normalized[2] is '-' or '.' or '_';
        }

        if (normalized.StartsWith("gpt-", StringComparison.Ordinal) && normalized.Length >= 5)
        {
            int idx = 4;
            int version = 0;
            int digits = 0;
            while (idx < normalized.Length && char.IsAsciiDigit(normalized[idx]))
            {
                version = (version * 10) + (normalized[idx] - '0');
                idx++;
                digits++;
            }

            if (digits > 0 && version >= 5 && (idx == normalized.Length || normalized[idx] is '-' or '.' or '_'))
            {
                return true;
            }
        }

        return false;
    }

    public static bool OmitTemperatureByDefault(string? model) => UsesMaxCompletionTokensByDefault(model);

    public static Dictionary<string, object> BuildPayload(
        OpenAiChatRequestOptions options,
        bool useMaxCompletionTokens,
        bool omitTemperature,
        bool omitStreamOptions,
        bool omitReasoningEffort = false)
    {
        var payload = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["model"] = options.Model.Trim(),
            ["messages"] = options.Messages
        };

        if (options.Stream)
        {
            payload["stream"] = true;
            if (options.IncludeUsageInStream && !omitStreamOptions)
            {
                payload["stream_options"] = new { include_usage = true };
            }
        }

        if (options.Temperature.HasValue && !omitTemperature)
        {
            payload["temperature"] = options.Temperature.Value;
        }

        if (options.MaxTokens is > 0)
        {
            payload[useMaxCompletionTokens ? "max_completion_tokens" : "max_tokens"] = options.MaxTokens.Value;
        }

        if (useMaxCompletionTokens && !omitReasoningEffort && UsesMaxCompletionTokensByDefault(options.Model))
        {
            payload["reasoning_effort"] = "low";
        }

        if (options.JsonObjectResponseFormat)
        {
            payload["response_format"] = new { type = "json_object" };
        }

        return payload;
    }

    public static async Task<OpenAiChatSendResult> SendWithCompatibilityFallbackAsync(
        HttpClient httpClient,
        Uri endpoint,
        string apiKey,
        OpenAiChatRequestOptions options,
        HttpCompletionOption completionOption,
        CancellationToken cancellationToken)
    {
        string cacheKey = $"{endpoint}|{NormalizeModelName(options.Model)}";
        CachedCapability cap = CapabilityCache.GetOrAdd(
            cacheKey,
            _ => new CachedCapability(
                UseMaxCompletionTokens: UsesMaxCompletionTokensByDefault(options.Model),
                OmitTemperature: OmitTemperatureByDefault(options.Model),
                OmitStreamOptions: false,
                OmitReasoningEffort: false));

        bool useMaxCompletionTokens = cap.UseMaxCompletionTokens;
        bool omitTemperature = cap.OmitTemperature;
        bool omitStreamOptions = cap.OmitStreamOptions;
        bool omitReasoningEffort = cap.OmitReasoningEffort;
        string trimmedKey = apiKey.Trim();

        for (int attempt = 0; attempt <= MaxCompatibilityRetries; attempt++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", trimmedKey);
            request.Content = JsonContent.Create(
                BuildPayload(options, useMaxCompletionTokens, omitTemperature, omitStreamOptions, omitReasoningEffort));

            HttpResponseMessage response = await httpClient
                .SendAsync(request, completionOption, cancellationToken)
                .ConfigureAwait(false);

            if (response.StatusCode != HttpStatusCode.BadRequest || attempt == MaxCompatibilityRetries)
            {
                if (response.IsSuccessStatusCode)
                {
                    CapabilityCache[cacheKey] = new CachedCapability(
                        useMaxCompletionTokens,
                        omitTemperature,
                        omitStreamOptions,
                        omitReasoningEffort);
                }

                return new OpenAiChatSendResult(response, null);
            }

            string errorBody = await response.Content
                .ReadAsStringAsync(cancellationToken)
                .ConfigureAwait(false);

            bool adjusted = false;

            if (options.MaxTokens is > 0)
            {
                if (!useMaxCompletionTokens && MentionsMaxTokensUnsupported(errorBody))
                {
                    useMaxCompletionTokens = true;
                    adjusted = true;
                }
                else if (useMaxCompletionTokens && MentionsMaxCompletionTokensUnsupported(errorBody))
                {
                    useMaxCompletionTokens = false;
                    adjusted = true;
                }
            }

            if (options.Temperature.HasValue && !omitTemperature && MentionsTemperatureUnsupported(errorBody))
            {
                omitTemperature = true;
                adjusted = true;
            }

            if (options.Stream && options.IncludeUsageInStream && !omitStreamOptions && MentionsStreamOptionsUnsupported(errorBody))
            {
                omitStreamOptions = true;
                adjusted = true;
            }

            if (!omitReasoningEffort && errorBody.Contains("reasoning_effort", StringComparison.OrdinalIgnoreCase))
            {
                omitReasoningEffort = true;
                adjusted = true;
            }

            if (!adjusted)
            {
                return new OpenAiChatSendResult(response, errorBody);
            }

            CapabilityCache[cacheKey] = new CachedCapability(
                useMaxCompletionTokens,
                omitTemperature,
                omitStreamOptions,
                omitReasoningEffort);

            response.Dispose();
        }

        throw new InvalidOperationException("Unexpected retry loop termination in OpenAiChatRequestBuilder.");
    }

    public static string ExtractErrorDetail(string? rawBody, string? fallbackReasonPhrase, int maxLength = 240)
    {
        if (string.IsNullOrWhiteSpace(rawBody))
        {
            return fallbackReasonPhrase ?? "Unknown error";
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(rawBody);
            if (doc.RootElement.TryGetProperty("error", out JsonElement err) &&
                err.ValueKind == JsonValueKind.Object &&
                err.TryGetProperty("message", out JsonElement msg) &&
                msg.ValueKind == JsonValueKind.String)
            {
                return Truncate(msg.GetString() ?? rawBody, maxLength);
            }
        }
        catch (JsonException)
        {
            // Ignore non-JSON error payloads.
        }

        return Truncate(rawBody, maxLength);
    }

    private static string NormalizeModelName(string? model)
    {
        if (string.IsNullOrWhiteSpace(model))
        {
            return string.Empty;
        }

        string trimmed = model.Trim().ToLowerInvariant();
        int slashIdx = trimmed.LastIndexOf('/');
        return slashIdx >= 0 && slashIdx < trimmed.Length - 1
            ? trimmed[(slashIdx + 1)..]
            : trimmed;
    }

    private static bool MentionsMaxTokensUnsupported(string errorBody)
    {
        return errorBody.Contains("max_tokens", StringComparison.OrdinalIgnoreCase) &&
               (errorBody.Contains("max_completion_tokens", StringComparison.OrdinalIgnoreCase) ||
                errorBody.Contains("unsupported", StringComparison.OrdinalIgnoreCase) ||
                errorBody.Contains("not supported", StringComparison.OrdinalIgnoreCase));
    }

    private static bool MentionsMaxCompletionTokensUnsupported(string errorBody)
    {
        return errorBody.Contains("max_completion_tokens", StringComparison.OrdinalIgnoreCase) &&
               (errorBody.Contains("unsupported", StringComparison.OrdinalIgnoreCase) ||
                errorBody.Contains("not supported", StringComparison.OrdinalIgnoreCase) ||
                errorBody.Contains("unknown", StringComparison.OrdinalIgnoreCase) ||
                errorBody.Contains("unrecognized", StringComparison.OrdinalIgnoreCase));
    }

    private static bool MentionsTemperatureUnsupported(string errorBody)
    {
        return errorBody.Contains("temperature", StringComparison.OrdinalIgnoreCase) &&
               (errorBody.Contains("unsupported", StringComparison.OrdinalIgnoreCase) ||
                errorBody.Contains("not supported", StringComparison.OrdinalIgnoreCase) ||
                errorBody.Contains("does not support", StringComparison.OrdinalIgnoreCase) ||
                errorBody.Contains("only the default", StringComparison.OrdinalIgnoreCase));
    }

    private static bool MentionsStreamOptionsUnsupported(string errorBody)
    {
        return errorBody.Contains("stream_options", StringComparison.OrdinalIgnoreCase) &&
               (errorBody.Contains("unsupported", StringComparison.OrdinalIgnoreCase) ||
                errorBody.Contains("not supported", StringComparison.OrdinalIgnoreCase) ||
                errorBody.Contains("unknown", StringComparison.OrdinalIgnoreCase));
    }

    private static string Truncate(string value, int maxLength)
    {
        string trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength] + "...";
    }
}
