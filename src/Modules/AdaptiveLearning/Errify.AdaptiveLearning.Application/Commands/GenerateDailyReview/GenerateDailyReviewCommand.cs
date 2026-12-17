using Errify.AdaptiveLearning.Application.Abstractions;
using Errify.AdaptiveLearning.Application.Models;
using Errify.AdaptiveLearning.Contracts;
using Errify.AdaptiveLearning.Domain.Entities;
using Errify.ErrorAnalysis.Contracts;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.AdaptiveLearning.Application.Commands.GenerateDailyReview;

public sealed record GenerateDailyReviewCommand(
    Guid UserId,
    int TargetQuestionCount = 12,
    string? ContentLevel = null,
    bool ForceRegenerate = false) : IRequest<Result<DailyReviewQueueDto>>;

public sealed class GenerateDailyReviewCommandHandler
    : IRequestHandler<GenerateDailyReviewCommand, Result<DailyReviewQueueDto>>
{
    private const int TopPatternLimit = 3;
    private const int MinTargetCount = 1;
    private const int MaxTargetCount = 20;

    private readonly IErrorAnalysisGateway _errorAnalysisGateway;
    private readonly IQuestionBankGateway _questionBankGateway;
    private readonly IDailyReviewQueueRepository _repository;
    private readonly IAdaptiveLearningUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public GenerateDailyReviewCommandHandler(
        IErrorAnalysisGateway errorAnalysisGateway,
        IQuestionBankGateway questionBankGateway,
        IDailyReviewQueueRepository repository,
        IAdaptiveLearningUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _errorAnalysisGateway = errorAnalysisGateway;
        _questionBankGateway = questionBankGateway;
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<DailyReviewQueueDto>> HandleAsync(
        GenerateDailyReviewCommand request,
        CancellationToken cancellationToken = default)
    {
        if (request.TargetQuestionCount < MinTargetCount || request.TargetQuestionCount > MaxTargetCount)
        {
            return Result.Failure<DailyReviewQueueDto>(AdaptiveLearningErrors.InvalidTargetCount);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        DateOnly today = DateOnly.FromDateTime(now.UtcDateTime);

        string? normalizedLevel = NormalizeLevel(request.ContentLevel);

        DailyReviewQueue? existing = await _repository
            .GetByUserAndDateAsync(request.UserId, today, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null && !request.ForceRegenerate)
        {
            IReadOnlyDictionary<Guid, QuestionPromptContract> existingPrompts = await _questionBankGateway
                .GetPromptsByIdsAsync(existing.Items.Select(static i => i.QuestionId).ToList(), cancellationToken)
                .ConfigureAwait(false);

            return Result.Success(existing.ToDto(existingPrompts));
        }

        IReadOnlyList<UserTopErrorContract> topErrors = await _errorAnalysisGateway
            .GetTopErrorsAsync(request.UserId, TopPatternLimit, cancellationToken)
            .ConfigureAwait(false);

        if (topErrors.Count == 0)
        {
            return Result.Failure<DailyReviewQueueDto>(AdaptiveLearningErrors.NoUserErrorsRecorded);
        }

        (List<DailyReviewItemSpec> specs, Dictionary<Guid, QuestionPromptContract> promptsById) =
            await GatherQuestionsAsync(topErrors, request.TargetQuestionCount, normalizedLevel, cancellationToken)
                .ConfigureAwait(false);

        if (specs.Count == 0)
        {
            return Result.Failure<DailyReviewQueueDto>(AdaptiveLearningErrors.NoQuestionsAvailable);
        }

        if (existing is not null)
        {
            _repository.Remove(existing);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        DailyReviewQueue queue = DailyReviewQueue.Create(
            Guid.NewGuid(),
            request.UserId,
            today,
            specs,
            now,
            normalizedLevel);

        await _repository.AddAsync(queue, cancellationToken).ConfigureAwait(false);
        _unitOfWork.EnqueueIntegrationEvent(new DailyReviewQueueGeneratedEvent(
            Guid.NewGuid(),
            queue.Id,
            queue.UserId,
            queue.Date,
            queue.Items.Count,
            now));
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(queue.ToDto(promptsById));
    }

    private async Task<(List<DailyReviewItemSpec> Specs, Dictionary<Guid, QuestionPromptContract> Prompts)> GatherQuestionsAsync(
        IReadOnlyList<UserTopErrorContract> topErrors,
        int targetCount,
        string? contentLevel,
        CancellationToken cancellationToken)
    {
        var specs = new List<DailyReviewItemSpec>(targetCount);
        var promptsById = new Dictionary<Guid, QuestionPromptContract>();
        var usedQuestionIds = new HashSet<Guid>();

        int baseShare = targetCount / topErrors.Count;
        int remainder = targetCount % topErrors.Count;

        for (int index = 0; index < topErrors.Count && specs.Count < targetCount; index++)
        {
            int desiredForPattern = baseShare + (index < remainder ? 1 : 0);
            if (desiredForPattern <= 0)
            {
                desiredForPattern = 1;
            }

            await AppendQuestionsForPatternAsync(
                topErrors[index].ErrorPatternCode,
                Math.Min(desiredForPattern, targetCount - specs.Count),
                contentLevel,
                specs,
                promptsById,
                usedQuestionIds,
                cancellationToken).ConfigureAwait(false);
        }

        // Top-up pass within requested level if any earlier pattern had fewer available questions
        for (int index = 0; index < topErrors.Count && specs.Count < targetCount; index++)
        {
            int remainingNeeded = targetCount - specs.Count;
            await AppendQuestionsForPatternAsync(
                topErrors[index].ErrorPatternCode,
                remainingNeeded,
                contentLevel,
                specs,
                promptsById,
                usedQuestionIds,
                cancellationToken).ConfigureAwait(false);
        }

        // Gentle adjacent-level fallback only if exact level didn't have enough questions
        if (!string.IsNullOrEmpty(contentLevel) && specs.Count < targetCount)
        {
            foreach (string fallbackLevel in GetAdjacentFallbackLevels(contentLevel))
            {
                for (int index = 0; index < topErrors.Count && specs.Count < targetCount; index++)
                {
                    await AppendQuestionsForPatternAsync(
                        topErrors[index].ErrorPatternCode,
                        targetCount - specs.Count,
                        fallbackLevel,
                        specs,
                        promptsById,
                        usedQuestionIds,
                        cancellationToken).ConfigureAwait(false);
                }
            }
        }

        return (specs, promptsById);
    }

    private async Task AppendQuestionsForPatternAsync(
        string patternCode,
        int count,
        string? contentLevel,
        List<DailyReviewItemSpec> specs,
        Dictionary<Guid, QuestionPromptContract> promptsById,
        HashSet<Guid> usedQuestionIds,
        CancellationToken cancellationToken)
    {
        if (count <= 0)
        {
            return;
        }

        IReadOnlyList<QuestionPromptContract> candidates = string.IsNullOrEmpty(contentLevel)
            ? await _questionBankGateway
                .GetRandomQuestionsByPatternAsync(patternCode, count, usedQuestionIds, cancellationToken)
                .ConfigureAwait(false)
            : await _questionBankGateway
                .GetRandomQuestionsByPatternAsync(patternCode, count, usedQuestionIds, contentLevel, cancellationToken)
                .ConfigureAwait(false);

        foreach (QuestionPromptContract prompt in candidates)
        {
            if (usedQuestionIds.Add(prompt.QuestionId))
            {
                specs.Add(new DailyReviewItemSpec(patternCode, prompt.QuestionId));
                promptsById[prompt.QuestionId] = prompt;
            }
        }
    }

    private static string? NormalizeLevel(string? contentLevel)
    {
        if (string.IsNullOrWhiteSpace(contentLevel))
        {
            return null;
        }

        string normalized = contentLevel.Trim().ToUpperInvariant();
        return normalized is "A1" or "A2" or "B1" or "B2" or "C1" or "C2" ? normalized : null;
    }

    private static IReadOnlyList<string> GetAdjacentFallbackLevels(string level) => level switch
    {
        "A1" => ["A2", "B1"],
        "A2" => ["A1", "B1"],
        "B1" => ["A2", "B2"],
        "B2" => ["B1", "C1"],
        "C1" => ["B2", "C2"],
        "C2" => ["C1", "B2"],
        _ => []
    };
}
