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

        IReadOnlyList<QuestionPromptContract> prompts = !string.IsNullOrWhiteSpace(request.ErrorPatternCode)
            ? await LoadPatternPromptsWithLevelPreferenceAsync(
                request.ErrorPatternCode.Trim().ToUpperInvariant(),
                request.QuestionCount,
                request.ContentLevel,
                cancellationToken).ConfigureAwait(false)
            : await _questionBankGateway
                .GetRandomQuestionsAsync(request.QuestionCount, request.ContentLevel, cancellationToken)
                .ConfigureAwait(false);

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

    private async Task<IReadOnlyList<QuestionPromptContract>> LoadPatternPromptsWithLevelPreferenceAsync(
        string patternCode,
        int targetCount,
        string? preferredLevel,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(preferredLevel))
        {
            return await _questionBankGateway
                .GetRandomQuestionsByPatternAsync(patternCode, targetCount, cancellationToken: cancellationToken)
                .ConfigureAwait(false);
        }

        string normalizedLevel = preferredLevel.Trim().ToUpperInvariant();
        var collected = new List<QuestionPromptContract>(targetCount);
        var usedIds = new HashSet<Guid>();

        IReadOnlyList<QuestionPromptContract> exactMatches = await _questionBankGateway
            .GetRandomQuestionsByPatternAsync(patternCode, targetCount, usedIds, normalizedLevel, cancellationToken)
            .ConfigureAwait(false);

        foreach (QuestionPromptContract q in exactMatches)
        {
            if (collected.Count < targetCount && usedIds.Add(q.QuestionId))
            {
                collected.Add(q);
            }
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
                .Select(static x => x.level);

            foreach (string neighborLevel in orderedNeighbors)
            {
                if (collected.Count >= targetCount)
                {
                    break;
                }

                IReadOnlyList<QuestionPromptContract> neighborMatches = await _questionBankGateway
                    .GetRandomQuestionsByPatternAsync(
                        patternCode,
                        targetCount - collected.Count,
                        usedIds,
                        neighborLevel,
                        cancellationToken)
                    .ConfigureAwait(false);

                foreach (QuestionPromptContract q in neighborMatches)
                {
                    if (collected.Count < targetCount && usedIds.Add(q.QuestionId))
                    {
                        collected.Add(q);
                    }
                }
            }
        }

        if (collected.Count < targetCount)
        {
            IReadOnlyList<QuestionPromptContract> fallback = await _questionBankGateway
                .GetRandomQuestionsByPatternAsync(
                    patternCode,
                    targetCount - collected.Count,
                    usedIds,
                    cancellationToken)
                .ConfigureAwait(false);

            foreach (QuestionPromptContract q in fallback)
            {
                if (collected.Count < targetCount && usedIds.Add(q.QuestionId))
                {
                    collected.Add(q);
                }
            }
        }

        return collected;
    }
}
