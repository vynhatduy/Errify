using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Serialization;
using Errify.AIIntegration.Application.Abstractions;
using Microsoft.Extensions.Options;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class OpenAiSpeechToTextGenerator : IAiSpeechToTextGenerator
{
    private readonly HttpClient _httpClient;
    private readonly AiIntegrationOptions _options;

    public OpenAiSpeechToTextGenerator(
        HttpClient httpClient,
        IOptions<AiIntegrationOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<string> TranscribeAsync(
        Stream audioStream,
        string fileName,
        string language,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(audioStream);

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new InvalidOperationException(
                "AiOptions:ApiKey is not configured. Supply it via environment variable AiOptions__ApiKey or User Secrets.");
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
        multipart.Add(new StringContent(_options.SttModel), "model");
        multipart.Add(new StringContent(normalizedLanguage), "language");

        using var request = new HttpRequestMessage(HttpMethod.Post, "audio/transcriptions");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey.Trim());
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
