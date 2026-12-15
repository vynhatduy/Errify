using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Audio;
using Errify.AIIntegration.Application.Models;
using Microsoft.Extensions.Options;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class OpenAiAudioGenerator : IAiAudioGenerator
{
    private readonly HttpClient _httpClient;
    private readonly AiIntegrationOptions _options;
    private readonly IAiRuntimeSettingsProvider? _runtimeSettingsProvider;

    public OpenAiAudioGenerator(
        HttpClient httpClient,
        IOptions<AiIntegrationOptions> options,
        IAiRuntimeSettingsProvider? runtimeSettingsProvider = null)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _runtimeSettingsProvider = runtimeSettingsProvider;
    }

    public async Task<byte[]> GenerateAudioAsync(
        string text,
        string voiceMode,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        EffectiveAiSettings? effective = _runtimeSettingsProvider is not null
            ? await _runtimeSettingsProvider.GetEffectiveSettingsAsync(cancellationToken).ConfigureAwait(false)
            : null;

        string apiKey = effective?.ApiKey ?? _options.ApiKey;
        string ttsModel = effective?.TtsModel ?? _options.TtsModel;
        string defaultVoice = effective?.DefaultVoice ?? _options.DefaultVoice;
        string baseUrl = effective?.BaseUrl ?? _options.BaseUrl;
        string provider = effective?.Provider ?? _options.Provider;

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(
                "AiOptions:ApiKey is not configured. Supply it in Admin AI Settings or via AiOptions__ApiKey.");
        }

        string normalizedVoice = string.IsNullOrWhiteSpace(voiceMode)
            ? defaultVoice
            : AudioKeyHasher.NormalizeVoice(voiceMode);

        Uri endpoint = Uri.TryCreate(baseUrl?.TrimEnd('/') + "/", UriKind.Absolute, out Uri? baseUri)
            ? new Uri(baseUri, "audio/speech")
            : new Uri("audio/speech", UriKind.Relative);

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        request.Content = JsonContent.Create(new
        {
            model = ttsModel,
            input = text.Trim(),
            voice = normalizedVoice,
            response_format = "mp3"
        });

        using HttpResponseMessage response = await _httpClient
            .SendAsync(request, cancellationToken)
            .ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            int statusCode = (int)response.StatusCode;
            string detail = await ReadSafeErrorDetailAsync(response, cancellationToken).ConfigureAwait(false);
            string hint = BuildTtsErrorHint(statusCode, provider, ttsModel);

            throw new AiAudioSynthesisException(
                $"HTTP {statusCode}: {detail}{hint}",
                statusCode);
        }

        byte[] audioBytes = await response.Content
            .ReadAsByteArrayAsync(cancellationToken)
            .ConfigureAwait(false);

        if (audioBytes.Length == 0)
        {
            throw new AiAudioSynthesisException("Provider trả về dữ liệu âm thanh rỗng.", (int)response.StatusCode);
        }

        return audioBytes;
    }

    internal static string BuildTtsErrorHint(int statusCode, string provider, string ttsModel)
    {
        bool isRealtimeModel = !string.IsNullOrWhiteSpace(ttsModel) &&
                               ttsModel.Contains("realtime", StringComparison.OrdinalIgnoreCase);

        if (isRealtimeModel)
        {
            return $" — Lưu ý: Model '{ttsModel.Trim()}' thuộc Realtime API, không hỗ trợ endpoint '/audio/speech'. Hãy dùng model TTS chuẩn như 'gpt-4o-mini-tts', 'tts-1' hoặc 'tts-1-hd'.";
        }

        return statusCode is 404 or 405
            ? $" — Lưu ý: Provider '{provider}' có thể không hỗ trợ endpoint OpenAI-compatible '/audio/speech'."
            : string.Empty;
    }

    internal static async Task<string> ReadSafeErrorDetailAsync(HttpResponseMessage response, CancellationToken ct)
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
                    err.ValueKind == JsonValueKind.Object &&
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
}
