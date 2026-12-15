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
    string? ContentLevel = null,
    int? QuestionCount = null,
    string? TenseGroup = null) : IRequest<Result<ReflexSessionDto>>;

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

        int? normalizedQuestionCount = request.QuestionCount is int requestedCount
            ? Math.Clamp(requestedCount, 5, 100)
            : null;
        string? normalizedTenseGroup = string.IsNullOrWhiteSpace(request.TenseGroup)
            ? null
            : request.TenseGroup.Trim();

        IReadOnlyList<ReflexQuestionPromptContract> prompts = (normalizedQuestionCount is null && normalizedTenseGroup is null)
            ? await _questionBankGateway
                .GetReflexClusteredQuestionsAsync(
                    weakPatterns,
                    clusterCount,
                    questionsPerCluster,
                    request.ContentLevel,
                    cancellationToken)
                .ConfigureAwait(false)
            : await _questionBankGateway
                .GetReflexClusteredQuestionsAsync(
                    weakPatterns,
                    clusterCount,
                    questionsPerCluster,
                    request.ContentLevel,
                    normalizedQuestionCount,
                    normalizedTenseGroup,
                    cancellationToken)
                .ConfigureAwait(false);

        if (prompts.Count == 0)
        {
            return Result.Failure<ReflexSessionDto>(LearningErrors.InsufficientQuestionsAvailable);
        }

        var clusterIndexByTag = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var sessionItems = new List<(Guid QuestionId, string SignalTag, int ClusterIndex, int OrderIndex, string Phase, string BaseVerb, string? PromptSentence)>(prompts.Count);

        bool hasTypedReflex = prompts.Any(static p => !string.IsNullOrEmpty(p.TenseGroup));
        for (int i = 0; i < prompts.Count; i++)
        {
            ReflexQuestionPromptContract prompt = prompts[i];
            int clusterIdx;
            string phase;
            if (hasTypedReflex)
            {
                if (!string.IsNullOrWhiteSpace(normalizedTenseGroup))
                {
                    clusterIdx = string.Equals(normalizedTenseGroup, "All", StringComparison.OrdinalIgnoreCase) ? 2 : 0;
                    phase = string.Equals(normalizedTenseGroup, "All", StringComparison.OrdinalIgnoreCase)
                        ? "Mixed"
                        : (!string.IsNullOrEmpty(prompt.TenseGroup) ? prompt.TenseGroup : "Mixed");
                }
                else if (normalizedQuestionCount is null)
                {
                    (clusterIdx, phase) = i switch
                    {
                        < 4 => (0, "BlockedPast"),
                        < 8 => (1, "BlockedPresent"),
                        _ => (2, "Mixed")
                    };
                }
                else
                {
                    int blockedPastCount = Math.Max(1, prompts.Count / 4);
                    int blockedPresentCount = Math.Max(1, prompts.Count / 4);
                    if (blockedPastCount + blockedPresentCount >= prompts.Count)
                    {
                        blockedPastCount = Math.Max(1, prompts.Count / 3);
                        blockedPresentCount = Math.Max(0, (prompts.Count - blockedPastCount) / 2);
                    }

                    (clusterIdx, phase) = i < blockedPastCount
                        ? (0, "BlockedPast")
                        : i < blockedPastCount + blockedPresentCount
                            ? (1, "BlockedPresent")
                            : (2, "Mixed");
                }
            }
            else
            {
                if (!clusterIndexByTag.TryGetValue(prompt.SignalTag, out clusterIdx))
                {
                    clusterIdx = clusterIndexByTag.Count;
                    clusterIndexByTag[prompt.SignalTag] = clusterIdx;
                }

                phase = clusterIdx == 0 ? "BlockedPast" : clusterIdx == 1 ? "BlockedPresent" : "Mixed";
            }

            sessionItems.Add((prompt.QuestionId, prompt.SignalTag, clusterIdx, i, phase, prompt.BaseVerb, prompt.Content));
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
        List<ReflexItemDto> allItems = session.Items
            .OrderBy(static i => i.OrderIndex)
            .Select(item =>
            {
                promptMap.TryGetValue(item.QuestionId, out ReflexQuestionPromptContract? prompt);
                List<ReflexOptionDto> options = prompt?.Options
                    .OrderBy(static o => o.DisplayOrder)
                    .Select(static o => new ReflexOptionDto(o.OptionId, o.Text, o.DisplayOrder))
                    .ToList() ?? [];

                return new ReflexItemDto(
                    item.QuestionId,
                    prompt?.Content ?? item.PromptSentence ?? string.Empty,
                    prompt?.ContentLevel ?? "A1",
                    item.SignalTag,
                    item.OrderIndex,
                    item.AttemptCount,
                    item.IsPassed,
                    options,
                    item.Phase,
                    !string.IsNullOrEmpty(prompt?.BaseVerb) ? prompt.BaseVerb : item.BaseVerb,
                    item.IsReviewItem);
            })
            .ToList();

        List<ReflexClusterDto> clusters = allItems
            .GroupBy(i =>
            {
                ReflexSessionItem? entity = session.Items.FirstOrDefault(e => e.OrderIndex == i.OrderIndex);
                return (entity?.ClusterIndex ?? 0, i.SignalTag);
            })
            .Select(g => new ReflexClusterDto(
                g.Key.Item1,
                g.Key.SignalTag,
                g.ToList()))
            .ToList();

        int passedCount = session.Items.Count(static i => i.IsPassed);
        ReflexSessionSummaryDto? summary = session.Status == Domain.Enums.LearningSessionStatus.Completed
            ? ComputeSummary(session)
            : null;

        return new ReflexSessionDto(
            session.Id,
            session.Status.ToString(),
            session.Items.Count,
            passedCount,
            session.StartedAtUtc,
            session.CompletedAtUtc,
            clusters,
            allItems,
            summary);
    }

    internal static ReflexSessionSummaryDto ComputeSummary(ReflexSession session)
    {
        List<ReflexSessionItem> initialItems = session.Items
            .Where(static i => !i.IsReviewItem)
            .OrderBy(static i => i.OrderIndex)
            .ToList();

        List<ReflexSessionItem> mixedItems = initialItems
            .Where(static i => string.Equals(i.Phase, "Mixed", StringComparison.OrdinalIgnoreCase))
            .ToList();

        List<ReflexSessionItem> metricItems = mixedItems.Count > 0 ? mixedItems : initialItems;
        int mixedTotal = metricItems.Count;
        int mixedCorrect = metricItems.Count(static i => i.FirstAttemptCorrect == true);
        int totalMainQuestions = initialItems.Count;
        int firstAttemptCorrectCount = initialItems.Count(static i => i.FirstAttemptCorrect == true);

        List<double> responseSeconds = initialItems
            .Where(static i => i.ResponseTimeMs.HasValue)
            .Select(static i => i.ResponseTimeMs!.Value / 1000.0)
            .OrderBy(static s => s)
            .ToList();

        double medianSeconds = 0;
        if (responseSeconds.Count > 0)
        {
            int mid = responseSeconds.Count / 2;
            medianSeconds = responseSeconds.Count % 2 == 1
                ? responseSeconds[mid]
                : (responseSeconds[mid - 1] + responseSeconds[mid]) / 2.0;
            medianSeconds = Math.Round(medianSeconds, 2);
        }

        List<ReflexWrongQuestionSummaryDto> wrongQuestions = initialItems
            .Where(static i => i.FirstAttemptCorrect == false)
            .Select(static i => new ReflexWrongQuestionSummaryDto(
                i.QuestionId,
                i.PromptSentence ?? string.Empty,
                i.BaseVerb,
                i.SignalTag,
                i.RecordedCorrectAnswer ?? string.Empty,
                i.RecordedRuleVi ?? string.Empty))
            .ToList();

        return new ReflexSessionSummaryDto(
            mixedCorrect,
            mixedTotal,
            medianSeconds,
            wrongQuestions,
            firstAttemptCorrectCount,
            totalMainQuestions);
    }
}
