using System.Runtime.CompilerServices;
using System.Text.Json;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;
using Errify.AIIntegration.Domain;
using Errify.QuestionBank.Contracts;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class AiCallContext : IAiCallContext
{
    public Guid? UserId { get; private set; }

    public bool IsAdmin { get; private set; }

    public void Set(Guid? userId, bool isAdmin)
    {
        UserId = userId;
        IsAdmin = isAdmin;
    }
}

public sealed class AiUsageCapture : IAiUsageCapture
{
    public bool HasValue { get; private set; }

    public long InputTokens { get; private set; }

    public long OutputTokens { get; private set; }

    public void Report(long inputTokens, long outputTokens)
    {
        HasValue = true;
        InputTokens = Math.Max(0, inputTokens);
        OutputTokens = Math.Max(0, outputTokens);
    }
}

internal static class MeteringHelpers
{
    public static long EstimateTokens(int characters) => (characters + 3L) / 4L;

    public static async Task EnsureAllowedAsync(
        IAiUsageGuard? guard,
        AiFeature feature,
        CancellationToken cancellationToken)
    {
        if (guard is null)
        {
            return;
        }

        AiUsageDecision decision = await guard.CheckAsync(feature, cancellationToken).ConfigureAwait(false);
        if (!decision.IsAllowed && decision.Error is not null)
        {
            throw new AiUsageLimitExceededException(decision.Error, decision.RetryAfter);
        }
    }
}

public sealed class MeteredAiAudioGenerator : IAiAudioGenerator
{
    private readonly IAiAudioGenerator _inner;
    private readonly IAiRuntimeSettingsProvider _settings;
    private readonly IAiUsageGuard? _guard;
    private readonly IAiUsageRecorder? _recorder;

    public MeteredAiAudioGenerator(
        IAiAudioGenerator inner,
        IAiRuntimeSettingsProvider settings,
        IAiUsageGuard? guard = null,
        IAiUsageRecorder? recorder = null)
    {
        _inner = inner;
        _settings = settings;
        _guard = guard;
        _recorder = recorder;
    }

    public async Task<byte[]> GenerateAudioAsync(
        string text,
        string voiceMode,
        CancellationToken cancellationToken = default)
    {
        await MeteringHelpers.EnsureAllowedAsync(_guard, AiFeature.Tts, cancellationToken).ConfigureAwait(false);

        byte[] bytes = await _inner.GenerateAudioAsync(text, voiceMode, cancellationToken).ConfigureAwait(false);

        if (_recorder is not null)
        {
            await _recorder.RecordAsync(
                new AiUsageRecord(AiFeature.Tts, _settings.GetCurrentSnapshot().TtsModel, 0, 0, text?.Length ?? 0),
                CancellationToken.None).ConfigureAwait(false);
        }

        return bytes;
    }
}

public sealed class MeteredAiSpeechToTextGenerator : IAiSpeechToTextGenerator
{
    /// <summary>Ước lượng tốc độ ghi âm webm/opus (~32 kbps) để quy đổi dung lượng sang thời lượng.</summary>
    private const decimal EstimatedBytesPerSecond = 4000m;

    private readonly IAiSpeechToTextGenerator _inner;
    private readonly IAiRuntimeSettingsProvider _settings;
    private readonly IAiUsageGuard? _guard;
    private readonly IAiUsageRecorder? _recorder;

    public MeteredAiSpeechToTextGenerator(
        IAiSpeechToTextGenerator inner,
        IAiRuntimeSettingsProvider settings,
        IAiUsageGuard? guard = null,
        IAiUsageRecorder? recorder = null)
    {
        _inner = inner;
        _settings = settings;
        _guard = guard;
        _recorder = recorder;
    }

    public async Task<string> TranscribeAsync(
        Stream audioStream,
        string fileName,
        string language,
        CancellationToken cancellationToken = default)
    {
        await MeteringHelpers.EnsureAllowedAsync(_guard, AiFeature.Stt, cancellationToken).ConfigureAwait(false);

        long length = audioStream is { CanSeek: true } ? audioStream.Length : 0;

        string transcript = await _inner
            .TranscribeAsync(audioStream, fileName, language, cancellationToken)
            .ConfigureAwait(false);

        if (_recorder is not null)
        {
            decimal seconds = length > 0 ? Math.Max(1m, length / EstimatedBytesPerSecond) : 15m;
            await _recorder.RecordAsync(
                new AiUsageRecord(AiFeature.Stt, _settings.GetCurrentSnapshot().SttModel, 0, 0, seconds / 60m),
                CancellationToken.None).ConfigureAwait(false);
        }

        return transcript;
    }
}

public sealed class MeteredAiTutorStreamingClient : IAiTutorStreamingClient
{
    private readonly IAiTutorStreamingClient _inner;
    private readonly IAiRuntimeSettingsProvider _settings;
    private readonly IAiUsageCapture? _capture;
    private readonly IAiUsageRecorder? _recorder;

    public MeteredAiTutorStreamingClient(
        IAiTutorStreamingClient inner,
        IAiRuntimeSettingsProvider settings,
        IAiUsageCapture? capture = null,
        IAiUsageRecorder? recorder = null)
    {
        _inner = inner;
        _settings = settings;
        _capture = capture;
        _recorder = recorder;
    }

    public string ProviderName => _inner.ProviderName;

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
        int outputChars = 0;
        bool started = false;

        try
        {
            await foreach (string chunk in _inner.StreamChatAsync(systemPrompt, userMessage, history, cancellationToken)
                               .WithCancellation(cancellationToken)
                               .ConfigureAwait(false))
            {
                started = true;
                outputChars += chunk.Length;
                yield return chunk;
            }
        }
        finally
        {
            if (started && _recorder is not null)
            {
                int historyChars = history?.Sum(static h => h.Content?.Length ?? 0) ?? 0;
                long input = MeteringHelpers.EstimateTokens((systemPrompt?.Length ?? 0) + historyChars + (userMessage?.Length ?? 0));
                long output = MeteringHelpers.EstimateTokens(outputChars);
                if (_capture is { HasValue: true })
                {
                    input = _capture.InputTokens;
                    output = _capture.OutputTokens;
                }

                await _recorder.RecordAsync(
                    new AiUsageRecord(AiFeature.Tutor, _settings.GetCurrentSnapshot().ChatModel, input, output, 0),
                    CancellationToken.None).ConfigureAwait(false);
            }
        }
    }
}

public sealed class MeteredAiQuestionGenerator : IAiQuestionGeneratorContract
{
    private const long EstimatedPromptTokens = 600;

    private readonly IAiQuestionGeneratorContract _inner;
    private readonly IAiRuntimeSettingsProvider _settings;
    private readonly IAiUsageGuard? _guard;
    private readonly IAiUsageCapture? _capture;
    private readonly IAiUsageRecorder? _recorder;

    public MeteredAiQuestionGenerator(
        IAiQuestionGeneratorContract inner,
        IAiRuntimeSettingsProvider settings,
        IAiUsageGuard? guard = null,
        IAiUsageCapture? capture = null,
        IAiUsageRecorder? recorder = null)
    {
        _inner = inner;
        _settings = settings;
        _guard = guard;
        _capture = capture;
        _recorder = recorder;
    }

    public string ProviderName => _inner.ProviderName;

    public async Task<IReadOnlyList<AiGeneratedQuestionContract>> GenerateAsync(
        AiQuestionGenerationContractRequest request,
        CancellationToken cancellationToken = default)
    {
        await MeteringHelpers.EnsureAllowedAsync(_guard, AiFeature.QuestionGeneration, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<AiGeneratedQuestionContract> result = await _inner
            .GenerateAsync(request, cancellationToken)
            .ConfigureAwait(false);

        if (_recorder is not null)
        {
            long input = EstimatedPromptTokens;
            long output = MeteringHelpers.EstimateTokens(JsonSerializer.Serialize(result).Length);
            if (_capture is { HasValue: true })
            {
                input = _capture.InputTokens;
                output = _capture.OutputTokens;
            }

            await _recorder.RecordAsync(
                new AiUsageRecord(AiFeature.QuestionGeneration, _settings.GetCurrentSnapshot().ChatModel, input, output, 0),
                CancellationToken.None).ConfigureAwait(false);
        }

        return result;
    }
}
