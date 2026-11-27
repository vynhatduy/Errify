using System.Runtime.CompilerServices;
using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Models;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class DynamicAiTutorStreamingClient : IAiTutorStreamingClient
{
    private readonly IAiRuntimeSettingsProvider _runtimeSettingsProvider;
    private readonly OpenAiTutorStreamingClient _openAiClient;
    private readonly FakeAiTutorStreamingClient _fakeClient;

    public DynamicAiTutorStreamingClient(
        IAiRuntimeSettingsProvider runtimeSettingsProvider,
        OpenAiTutorStreamingClient openAiClient,
        FakeAiTutorStreamingClient fakeClient)
    {
        _runtimeSettingsProvider = runtimeSettingsProvider;
        _openAiClient = openAiClient;
        _fakeClient = fakeClient;
    }

    public string ProviderName
    {
        get
        {
            EffectiveAiSettings snapshot = _runtimeSettingsProvider.GetCurrentSnapshot();
            return snapshot.UseRealAi ? snapshot.Provider : _fakeClient.ProviderName;
        }
    }

    public async IAsyncEnumerable<string> StreamChatAsync(
        string systemPrompt,
        string userMessage,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        EffectiveAiSettings effective = await _runtimeSettingsProvider
            .GetEffectiveSettingsAsync(cancellationToken)
            .ConfigureAwait(false);

        IAiTutorStreamingClient target = effective.UseRealAi
            ? _openAiClient
            : _fakeClient;

        await foreach (string chunk in target.StreamChatAsync(systemPrompt, userMessage, cancellationToken)
                           .WithCancellation(cancellationToken)
                           .ConfigureAwait(false))
        {
            yield return chunk;
        }
    }
}
