using Errify.Learning.Application.Abstractions;
using Errify.Learning.Application.Models;
using Errify.Learning.Domain.Entities;
using Errify.Learning.Domain.Enums;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Learning.Application.Commands.StartSession;

public sealed record StartSessionCommand(
    Guid UserId,
    int QuestionCount = 5,
    string? ContentLevel = null,
    string? ErrorPatternCode = null,
    LearningSessionMode Mode = LearningSessionMode.Standard,
    Guid? SourceCardId = null) : IRequest<Result<LearningSessionDto>>;

public sealed class StartSessionCommandHandler
    : IRequestHandler<StartSessionCommand, Result<LearningSessionDto>>
{
    private const int MinQuestionCount = 1;
    private const int MaxQuestionCount = 50;
    private static readonly string[] CefrOrder = ["A1", "A2", "B1", "B2", "C1", "C2"];

    private readonly IQuestionBankGateway _questionBankGateway;
    private readonly ILearningSessionRepository _repository;
    private readonly ILearningUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public StartSessionCommandHandler(
        IQuestionBankGateway questionBankGateway,
        ILearningSessionRepository repository,
        ILearningUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _questionBankGateway = questionBankGateway;
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<LearningSessionDto>> HandleAsync(
        StartSessionCommand request,
        CancellationToken cancellationToken = default)
    {
        if (request.QuestionCount < MinQuestionCount || request.QuestionCount > MaxQuestionCount)
        {
            return Result.Failure<LearningSessionDto>(LearningErrors.InvalidQuestionCount);
        }

        IReadOnlyList<Guid> recentQuestionIds = await _repository
            .GetRecentQuestionIdsAsync(request.UserId, maxQuestions: 50, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<QuestionPromptContract> prompts = !string.IsNullOrWhiteSpace(request.ErrorPatternCode)
            ? await LoadPatternPromptsWithLevelPreferenceAsync(
                request.ErrorPatternCode.Trim().ToUpperInvariant(),
                request.QuestionCount,
                request.ContentLevel,
                recentQuestionIds,
                cancellationToken).ConfigureAwait(false)
            : await LoadStandardPromptsExcludingRecentAsync(
                request.QuestionCount,
                request.ContentLevel,
                recentQuestionIds,
                cancellationToken).ConfigureAwait(false);

        if (prompts.Count == 0)
        {
            return Result.Failure<LearningSessionDto>(LearningErrors.InsufficientQuestionsAvailable);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        LearningSession session = LearningSession.Start(
            Guid.NewGuid(),
            request.UserId,
            prompts.Select(static p => p.QuestionId),
            now,
            request.Mode,
            request.SourceCardId,
            request.ErrorPatternCode);

        await _repository.AddAsync(session, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        Dictionary<Guid, QuestionPromptContract> promptsById = prompts.ToDictionary(static p => p.QuestionId);
        return Result.Success(session.ToDto(promptsById));
    }

    private async Task<IReadOnlyList<QuestionPromptContract>> LoadStandardPromptsExcludingRecentAsync(
        int targetCount,
        string? contentLevel,
        IReadOnlyCollection<Guid> recentQuestionIds,
        CancellationToken cancellationToken)
    {
        if (recentQuestionIds.Count == 0)
        {
            return await _questionBankGateway
                .GetRandomQuestionsAsync(targetCount, contentLevel, cancellationToken)
                .ConfigureAwait(false);
        }

        var collected = new List<QuestionPromptContract>(targetCount);
        var usedIds = new HashSet<Guid>();

        IReadOnlyList<QuestionPromptContract> fresh = await _questionBankGateway
            .GetRandomQuestionsAsync(targetCount, contentLevel, recentQuestionIds, cancellationToken)
            .ConfigureAwait(false);

        foreach (QuestionPromptContract q in fresh)
        {
            if (collected.Count < targetCount && usedIds.Add(q.QuestionId))
            {
                collected.Add(q);
            }
        }

        if (collected.Count < targetCount)
        {
            // Soft exclusion fallback: fill remaining slots without duplicating within this session.
            IReadOnlyList<QuestionPromptContract> backfill = await _questionBankGateway
                .GetRandomQuestionsAsync(targetCount, contentLevel, usedIds, cancellationToken)
                .ConfigureAwait(false);

            foreach (QuestionPromptContract q in backfill)
            {
                if (collected.Count < targetCount && usedIds.Add(q.QuestionId))
                {
                    collected.Add(q);
                }
            }
        }

        return collected;
    }

    private async Task<IReadOnlyList<QuestionPromptContract>> LoadPatternPromptsWithLevelPreferenceAsync(
        string patternCode,
        int targetCount,
        string? preferredLevel,
        IReadOnlyCollection<Guid> recentQuestionIds,
        CancellationToken cancellationToken)
    {
        var collected = new List<QuestionPromptContract>(targetCount);
        var usedIds = new HashSet<Guid>();
        var excludeWithRecent = new HashSet<Guid>(recentQuestionIds);

        async Task AppendAsync(int needed, IReadOnlyCollection<Guid> exclude, string? level)
        {
            if (needed <= 0)
            {
                return;
            }

            IReadOnlyList<QuestionPromptContract> batch = string.IsNullOrWhiteSpace(level)
                ? await _questionBankGateway
                    .GetRandomQuestionsByPatternAsync(patternCode, needed, exclude, cancellationToken)
                    .ConfigureAwait(false)
                : await _questionBankGateway
                    .GetRandomQuestionsByPatternAsync(patternCode, needed, exclude, level, cancellationToken)
                    .ConfigureAwait(false);

            foreach (QuestionPromptContract q in batch)
            {
                if (collected.Count < targetCount && usedIds.Add(q.QuestionId))
                {
                    collected.Add(q);
                    excludeWithRecent.Add(q.QuestionId);
                }
            }
        }

        if (string.IsNullOrWhiteSpace(preferredLevel))
        {
            // Prefer unseen questions first, then softly backfill from recently seen if pool is small.
            await AppendAsync(targetCount, excludeWithRecent, level: null).ConfigureAwait(false);
            if (collected.Count < targetCount)
            {
                await AppendAsync(targetCount - collected.Count, usedIds, level: null).ConfigureAwait(false);
            }

            return collected;
        }

        string normalizedLevel = preferredLevel.Trim().ToUpperInvariant();

        // Pass 1: exact preferred level, excluding recent questions.
        await AppendAsync(targetCount, excludeWithRecent, normalizedLevel).ConfigureAwait(false);

        // Pass 2: exact preferred level, allowing recent questions if unseen exact-level pool is exhausted.
        if (collected.Count < targetCount && recentQuestionIds.Count > 0)
        {
            await AppendAsync(targetCount - collected.Count, usedIds, normalizedLevel).ConfigureAwait(false);
        }

        if (collected.Count >= targetCount)
        {
            return collected;
        }

        int preferredIdx = Array.FindIndex(CefrOrder, l => string.Equals(l, normalizedLevel, StringComparison.OrdinalIgnoreCase));
        if (preferredIdx >= 0)
        {
            var orderedNeighbors = CefrOrder
                .Select((level, idx) => (level, distance: Math.Abs(idx - preferredIdx), idx))
                .Where(static x => x.distance > 0)
                .OrderBy(static x => x.distance)
                .ThenBy(static x => x.idx)
                .Select(static x => x.level)
                .ToList();

            // Pass 3: adjacent CEFR levels excluding recent questions first.
            foreach (string neighborLevel in orderedNeighbors)
            {
                if (collected.Count >= targetCount)
                {
                    break;
                }

                await AppendAsync(targetCount - collected.Count, excludeWithRecent, neighborLevel).ConfigureAwait(false);
            }

            // Pass 4: adjacent CEFR levels allowing recent questions if still short.
            foreach (string neighborLevel in orderedNeighbors)
            {
                if (collected.Count >= targetCount)
                {
                    break;
                }

                await AppendAsync(targetCount - collected.Count, usedIds, neighborLevel).ConfigureAwait(false);
            }
        }

        if (collected.Count < targetCount)
        {
            await AppendAsync(targetCount - collected.Count, usedIds, level: null).ConfigureAwait(false);
        }

        return collected;
    }
}
