namespace Errify.AIIntegration.Application.Abstractions;

public interface IAiTutorStreamingClient
{
    string ProviderName { get; }

    IAsyncEnumerable<string> StreamChatAsync(
        string systemPrompt,
        string userMessage,
        CancellationToken cancellationToken = default);
}
