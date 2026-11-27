using System.Net.Http.Headers;
using System.Net.Http.Json;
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

        response.EnsureSuccessStatusCode();

        return await response.Content
            .ReadAsByteArrayAsync(cancellationToken)
            .ConfigureAwait(false);
    }
}
