using Errify.ErrorAnalysis.Contracts;
using Errify.Learning.Application.Abstractions;
using Errify.Learning.Application.Models;
using Errify.Learning.Domain.Entities;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Learning.Application.Commands.StartReflexSession;

public sealed record StartReflexSessionCommand(
    Guid UserId,
    int ClusterCount = 3,
    int QuestionsPerCluster = 3,
    string? ContentLevel = null) : IRequest<Result<ReflexSessionDto>>;

public sealed class StartReflexSessionCommandHandler
    : IRequestHandler<StartReflexSessionCommand, Result<ReflexSessionDto>>
{
    private readonly IReflexSessionRepository _repository;
    private readonly ILearningUnitOfWork _unitOfWork;
    private readonly IQuestionBankGateway _questionBankGateway;
    private readonly IErrorAnalysisGateway _errorAnalysisGateway;
    private readonly TimeProvider _timeProvider;

    public StartReflexSessionCommandHandler(
        IReflexSessionRepository repository,
        ILearningUnitOfWork unitOfWork,
        IQuestionBankGateway questionBankGateway,
        IErrorAnalysisGateway errorAnalysisGateway,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _questionBankGateway = questionBankGateway;
        _errorAnalysisGateway = errorAnalysisGateway;
        _timeProvider = timeProvider;
    }

    public async Task<Result<ReflexSessionDto>> HandleAsync(
        StartReflexSessionCommand request,
        CancellationToken cancellationToken = default)
    {
        int clusterCount = Math.Clamp(request.ClusterCount, 1, 6);
        int questionsPerCluster = Math.Clamp(request.QuestionsPerCluster, 1, 6);

        IReadOnlyList<UserTopErrorContract> topErrors = await _errorAnalysisGateway
            .GetTopErrorsAsync(request.UserId, 5, cancellationToken)
            .ConfigureAwait(false);

        List<string> weakPatterns = topErrors
            .Select(static e => e.ErrorPatternCode)
            .ToList();

        IReadOnlyList<ReflexQuestionPromptContract> prompts = await _questionBankGateway
            .GetReflexClusteredQuestionsAsync(
                weakPatterns,
                clusterCount,
                questionsPerCluster,
                request.ContentLevel,
                cancellationToken)
            .ConfigureAwait(false);

        if (prompts.Count == 0)
        {
            return Result.Failure<ReflexSessionDto>(LearningErrors.InsufficientQuestionsAvailable);
        }

        var clusterIndexByTag = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var sessionItems = new List<(Guid QuestionId, string SignalTag, int ClusterIndex, int OrderIndex)>(prompts.Count);

        for (int i = 0; i < prompts.Count; i++)
        {
            ReflexQuestionPromptContract prompt = prompts[i];
            if (!clusterIndexByTag.TryGetValue(prompt.SignalTag, out int clusterIdx))
            {
                clusterIdx = clusterIndexByTag.Count;
                clusterIndexByTag[prompt.SignalTag] = clusterIdx;
            }

            sessionItems.Add((prompt.QuestionId, prompt.SignalTag, clusterIdx, i));
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        var session = ReflexSession.Start(Guid.NewGuid(), request.UserId, sessionItems, now);

        await _repository.AddAsync(session, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Dictionary<Guid, ReflexQuestionPromptContract> promptMap = prompts.ToDictionary(static p => p.QuestionId);
        return Result.Success(MapToDto(session, promptMap));
    }

    internal static ReflexSessionDto MapToDto(
        ReflexSession session,
        IReadOnlyDictionary<Guid, ReflexQuestionPromptContract> promptMap)
    {
        List<ReflexClusterDto> clusters = session.Items
            .OrderBy(static i => i.ClusterIndex)
            .ThenBy(static i => i.OrderIndex)
            .GroupBy(static i => (i.ClusterIndex, i.SignalTag))
            .Select(g => new ReflexClusterDto(
                g.Key.ClusterIndex,
                g.Key.SignalTag,
                g.Select(item =>
                {
                    promptMap.TryGetValue(item.QuestionId, out ReflexQuestionPromptContract? prompt);
                    List<ReflexOptionDto> options = prompt?.Options
                        .OrderBy(static o => o.DisplayOrder)
                        .Select(static o => new ReflexOptionDto(o.OptionId, o.Text, o.DisplayOrder))
                        .ToList() ?? [];

                    return new ReflexItemDto(
                        item.QuestionId,
                        prompt?.Content ?? string.Empty,
                        prompt?.ContentLevel ?? "A1",
                        item.SignalTag,
                        item.OrderIndex,
                        item.AttemptCount,
                        item.IsPassed,
                        options);
                }).ToList()))
            .ToList();

        int passedCount = session.Items.Count(static i => i.IsPassed);
        return new ReflexSessionDto(
            session.Id,
            session.Status.ToString(),
            session.Items.Count,
            passedCount,
            session.StartedAtUtc,
            session.CompletedAtUtc,
            clusters);
    }
}
