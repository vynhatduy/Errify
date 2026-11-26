using System.Net.Http.Headers;
using System.Net.Http.Json;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Audio;
using Microsoft.Extensions.Options;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class OpenAiAudioGenerator : IAiAudioGenerator
{
    private readonly HttpClient _httpClient;
    private readonly AiIntegrationOptions _options;

    public OpenAiAudioGenerator(
        HttpClient httpClient,
        IOptions<AiIntegrationOptions> options)
    {
        _httpClient = httpClient;
        _options = options.Value;
    }

    public async Task<byte[]> GenerateAudioAsync(
        string text,
        string voiceMode,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        if (string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            throw new InvalidOperationException(
                "AiOptions:ApiKey is not configured. Supply it via environment variable AiOptions__ApiKey or User Secrets.");
        }

        string normalizedVoice = string.IsNullOrWhiteSpace(voiceMode)
            ? _options.DefaultVoice
            : AudioKeyHasher.NormalizeVoice(voiceMode);

        using var request = new HttpRequestMessage(HttpMethod.Post, "audio/speech");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey.Trim());
        request.Content = JsonContent.Create(new
        {
            model = _options.TtsModel,
            input = text.Trim(),
            voice = normalizedVoice,
            response_format = "mp3"
        });

        using HttpResponseMessage response = await _httpClient
            .SendAsync(request, cancellationToken)
            .ConfigureAwait(false);

        response.EnsureSuccessStatusCode();

        return await response.Content
            .ReadAsByteArrayAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
