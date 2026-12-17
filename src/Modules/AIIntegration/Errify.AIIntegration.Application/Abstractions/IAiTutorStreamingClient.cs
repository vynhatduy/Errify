namespace Errify.AIIntegration.Application.Abstractions;

public sealed record TutorChatTurn(string Role, string Content);

public interface IAiTutorStreamingClient
{
    string ProviderName { get; }

    IAsyncEnumerable<string> StreamChatAsync(
        string systemPrompt,
        string userMessage,
        CancellationToken cancellationToken = default);

    IAsyncEnumerable<string> StreamChatAsync(
        string systemPrompt,
        string userMessage,
        IReadOnlyList<TutorChatTurn>? history,
        CancellationToken cancellationToken = default) =>
        StreamChatAsync(systemPrompt, userMessage, cancellationToken);
}
