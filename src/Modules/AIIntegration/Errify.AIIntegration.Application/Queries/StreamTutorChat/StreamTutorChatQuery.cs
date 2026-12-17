using Errify.AIIntegration.Application.Abstractions;
using Errify.AIIntegration.Application.Tutor;
using Errify.ErrorAnalysis.Contracts;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Errify.UserProfile.Contracts;

namespace Errify.AIIntegration.Application.Queries.StreamTutorChat;

public sealed record TutorStreamResponse(
    string SystemPrompt,
    IAsyncEnumerable<string> Chunks);

public sealed record StreamTutorChatQuery(
    Guid UserId,
    Guid SessionId,
    Guid QuestionId,
    string UserMessage,
    IReadOnlyList<TutorChatTurn>? History = null) : IRequest<Result<TutorStreamResponse>>;

public static class TutorErrors
{
    public static readonly Error EmptyMessage = new(
        "Tutor.EmptyMessage",
        "Nội dung tin nhắn gửi tới gia sư AI không được để trống.");

    public static readonly Error MessageTooLong = new(
        "Tutor.MessageTooLong",
        "Tin nhắn gửi tới gia sư AI không được vượt quá 2.000 ký tự.");

    public static readonly Error QuestionNotFound = new(
        "Tutor.QuestionNotFound",
        "Không tìm thấy câu hỏi để tạo ngữ cảnh cho gia sư AI.");
}

public sealed class StreamTutorChatQueryHandler
    : IRequestHandler<StreamTutorChatQuery, Result<TutorStreamResponse>>
{
    private const int MaxHistoryErrors = 5;
    public const int MaxUserMessageLength = 2000;

    private readonly IQuestionBankGateway _questionBankGateway;
    private readonly IErrorAnalysisGateway _errorAnalysisGateway;
    private readonly IUserProfileGateway _userProfileGateway;
    private readonly IAiTutorStreamingClient _streamingClient;

    public StreamTutorChatQueryHandler(
        IQuestionBankGateway questionBankGateway,
        IErrorAnalysisGateway errorAnalysisGateway,
        IUserProfileGateway userProfileGateway,
        IAiTutorStreamingClient streamingClient)
    {
        _questionBankGateway = questionBankGateway;
        _errorAnalysisGateway = errorAnalysisGateway;
        _userProfileGateway = userProfileGateway;
        _streamingClient = streamingClient;
    }

    public async Task<Result<TutorStreamResponse>> HandleAsync(
        StreamTutorChatQuery request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.UserMessage))
        {
            return Result.Failure<TutorStreamResponse>(TutorErrors.EmptyMessage);
        }

        if (request.UserMessage.Trim().Length > MaxUserMessageLength)
        {
            return Result.Failure<TutorStreamResponse>(TutorErrors.MessageTooLong);
        }

        Task<QuestionTutorContextContract?> questionTask = request.QuestionId != Guid.Empty
            ? _questionBankGateway.GetTutorContextAsync(request.QuestionId, cancellationToken)
            : Task.FromResult<QuestionTutorContextContract?>(null);
        Task<IReadOnlyList<UserTopErrorContract>> errorsTask = _errorAnalysisGateway
            .GetTopErrorsAsync(request.UserId, MaxHistoryErrors, cancellationToken);
        Task<UserTutorPreferencesContract> prefsTask = _userProfileGateway
            .GetTutorPreferencesAsync(request.UserId, cancellationToken);

        await Task.WhenAll(questionTask, errorsTask, prefsTask).ConfigureAwait(false);

        QuestionTutorContextContract? questionContext = questionTask.Result;
        if (request.QuestionId != Guid.Empty && questionContext is null)
        {
            return Result.Failure<TutorStreamResponse>(TutorErrors.QuestionNotFound);
        }

        IReadOnlyList<UserTopErrorContract> userErrorHistory = errorsTask.Result;
        UserTutorPreferencesContract preferences = prefsTask.Result;

        var promptContext = new TutorPromptContext(
            request.SessionId,
            questionContext?.Content ?? "Hỏi đáp tiếng Anh tự do cùng Gia sư AI Errify.",
            questionContext?.ContentLevel ?? "B1",
            questionContext?.ErrorPatternCodes ?? [],
            userErrorHistory,
            preferences.ToneMode,
            preferences.ExplanationLanguage);

        string systemPrompt = TutorPromptBuilder.BuildSystemPrompt(promptContext);

        string trimmedMessage = request.UserMessage.Trim();
        IAsyncEnumerable<string> stream = request.History is { Count: > 0 }
            ? _streamingClient.StreamChatAsync(systemPrompt, trimmedMessage, request.History, cancellationToken)
            : _streamingClient.StreamChatAsync(systemPrompt, trimmedMessage, cancellationToken);

        return Result.Success(new TutorStreamResponse(systemPrompt, stream));
    }
}
