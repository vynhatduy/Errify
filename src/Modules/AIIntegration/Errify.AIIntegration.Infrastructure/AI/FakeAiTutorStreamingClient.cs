using System.Runtime.CompilerServices;
using Errify.AIIntegration.Application.Abstractions;

namespace Errify.AIIntegration.Infrastructure.AI;

public sealed class FakeAiTutorStreamingClient : IAiTutorStreamingClient
{
    public string ProviderName => "FakeAiTutorProvider";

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
        string contextNote = history is { Count: > 0 }
            ? $"Tiếp nối {history.Count} lượt trao đổi trước, "
            : "Hãy chú ý cấu trúc ngữ pháp trọng tâm của câu hỏi này. ";

        string[] chunks =
        [
            contextNote,
            $"với câu hỏi bạn vừa nêu (\"{userMessage}\"), ",
            "bạn cần kiểm tra thì của động từ và sự hòa hợp chủ ngữ - vị ngữ để tránh bẫy dịch từng từ."
        ];

        foreach (string chunk in chunks)
        {
            cancellationToken.ThrowIfCancellationRequested();
            await Task.Yield();
            yield return chunk;
        }
    }
}
