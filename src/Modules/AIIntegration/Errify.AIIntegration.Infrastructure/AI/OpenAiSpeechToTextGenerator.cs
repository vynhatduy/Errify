using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Microsoft.Extensions.Options;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class OpenAiSpeechToTextGenerator : IAiSpeechToTextGenerator
{
    private readonly HttpClient _httpClient;
    private readonly AiIntegrationOptions _options;
    private readonly IAiRuntimeSettingsProvider? _runtimeSettingsProvider;

    public OpenAiSpeechToTextGenerator(
        HttpClient httpClient,
        IOptions<AiIntegrationOptions> options,
        IAiRuntimeSettingsProvider? runtimeSettingsProvider = null)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _runtimeSettingsProvider = runtimeSettingsProvider;
    }

    public async Task<string> TranscribeAsync(
        Stream audioStream,
        string fileName,
        string language,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audioStream);

        EffectiveAiSettings? effective = _runtimeSettingsProvider is not null
            ? await _runtimeSettingsProvider.GetEffectiveSettingsAsync(cancellationToken).ConfigureAwait(false)
            : null;

        string apiKey = effective?.ApiKey ?? _options.ApiKey;
        string sttModel = effective?.SttModel ?? _options.SttModel;
        string baseUrl = effective?.BaseUrl ?? _options.BaseUrl;

        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new InvalidOperationException(
                "AiOptions:ApiKey is not configured. Supply it in Admin AI Settings or via AiOptions__ApiKey.");
        }

        byte[] audioBytes;
        using (var buffer = new MemoryStream())
        {
            await audioStream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            audioBytes = buffer.ToArray();
        }

        string normalizedFileName = string.IsNullOrWhiteSpace(fileName)
            ? "recording.webm"
            : Path.GetFileName(fileName.Trim());
        string normalizedLanguage = string.IsNullOrWhiteSpace(language)
            ? "en"
            : language.Trim().ToLowerInvariant();

        using var multipart = new MultipartFormDataContent();
        using var fileContent = new ByteArrayContent(audioBytes);
        fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        multipart.Add(fileContent, "file", normalizedFileName);
        multipart.Add(new StringContent(sttModel), "model");
        multipart.Add(new StringContent(normalizedLanguage), "language");

        Uri endpoint = Uri.TryCreate(baseUrl?.TrimEnd('/') + "/", UriKind.Absolute, out Uri? baseUri)
            ? new Uri(baseUri, "audio/transcriptions")
            : new Uri("audio/transcriptions", UriKind.Relative);

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey.Trim());
        request.Content = multipart;

        using HttpResponseMessage response = await _httpClient
            .SendAsync(request, cancellationToken)
            .ConfigureAwait(false);

        response.EnsureSuccessStatusCode();

        string json = await response.Content
            .ReadAsStringAsync(cancellationToken)
            .ConfigureAwait(false);

        WhisperTranscriptEnvelope? parsed = JsonSerializer.Deserialize<WhisperTranscriptEnvelope>(json);
        return parsed?.Text?.Trim() ?? string.Empty;
    }

    private sealed class WhisperTranscriptEnvelope
    {
        [JsonPropertyName("text")]
        public string? Text { get; set; }
    }
}
