using Errify.Gamification.Contracts;
using Errify.Learning.Application.Abstractions;
using Errify.Learning.Application.Models;
using Errify.Learning.Contracts;
using Errify.Learning.Domain.Entities;
using Errify.Learning.Domain.Enums;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Learning.Application.Commands.SubmitAnswer;

public sealed record SubmitAnswerCommand(
    Guid SessionId,
    Guid UserId,
    Guid QuestionId,
    Guid AnswerOptionId) : IRequest<Result<SubmitAnswerResultDto>>;

public sealed class SubmitAnswerCommandHandler
    : IRequestHandler<SubmitAnswerCommand, Result<SubmitAnswerResultDto>>
{
    private readonly ILearningSessionRepository _repository;
    private readonly ILearningUnitOfWork _unitOfWork;
    private readonly IQuestionBankGateway _questionBankGateway;
    private readonly TimeProvider _timeProvider;
    private readonly ICardAwardGateway? _cardAwardGateway;

    public SubmitAnswerCommandHandler(
        ILearningSessionRepository repository,
        ILearningUnitOfWork unitOfWork,
        IQuestionBankGateway questionBankGateway,
        TimeProvider timeProvider,
        ICardAwardGateway? cardAwardGateway = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _questionBankGateway = questionBankGateway;
        _timeProvider = timeProvider;
        _cardAwardGateway = cardAwardGateway;
    }

    public async Task<Result<SubmitAnswerResultDto>> HandleAsync(
        SubmitAnswerCommand request,
        CancellationToken cancellationToken = default)
    {
        LearningSession? session = await _repository
            .GetByIdAsync(request.SessionId, cancellationToken)
            .ConfigureAwait(false);

        if (session is null)
        {
            return Result.Failure<SubmitAnswerResultDto>(LearningErrors.SessionNotFound);
        }

        if (session.UserId != request.UserId)
        {
            return Result.Failure<SubmitAnswerResultDto>(LearningErrors.ForbiddenSessionAccess);
        }

        QuestionEvaluationContract? evaluation = await _questionBankGateway
            .EvaluateAnswerAsync(request.QuestionId, request.AnswerOptionId, cancellationToken)
            .ConfigureAwait(false);

        if (evaluation is null)
        {
            return Result.Failure<SubmitAnswerResultDto>(LearningErrors.InvalidAnswerOption);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        session.SubmitAnswer(request.QuestionId, request.AnswerOptionId, evaluation.IsCorrect, now);

        if (!evaluation.IsCorrect)
        {
            _unitOfWork.EnqueueIntegrationEvent(new QuestionFailedIntegrationEvent(
                Guid.NewGuid(),
                session.Id,
                session.UserId,
                request.QuestionId,
                request.AnswerOptionId,
                evaluation.ErrorPatternCodes,
                now));
        }

        if (session.Status == LearningSessionStatus.Completed)
        {
            _unitOfWork.EnqueueIntegrationEvent(new LearningSessionCompletedIntegrationEvent(
                Guid.NewGuid(),
                session.Id,
                session.UserId,
                session.Score,
                session.Questions.Count,
                now));
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ConcurrencyConflictException)
        {
            return Result.Failure<SubmitAnswerResultDto>(LearningErrors.ConcurrencyConflict);
        }

        IReadOnlyList<AwardedCardDto> awardedCards = [];
        if (evaluation.IsCorrect &&
            session.Mode == LearningSessionMode.Standard &&
            _cardAwardGateway is not null &&
            evaluation.ErrorPatternCodes.Count > 0)
        {
            IReadOnlyList<AwardedCardContract> awarded = await _cardAwardGateway
                .AwardForCorrectAnswerAsync(session.UserId, evaluation.ErrorPatternCodes, cancellationToken)
                .ConfigureAwait(false);

            if (awarded.Count > 0)
            {
                awardedCards = awarded
                    .Select(static c => new AwardedCardDto(
                        c.CardId,
                        c.Code,
                        c.Title,
                        c.Description,
                        c.Category,
                        c.Rarity,
                        c.IconKey,
                        c.IsFirstTime,
                        c.NewQuantity,
                        c.RecipientNumber))
                    .ToList();
            }
        }

        int? earnedXp = session.Status == LearningSessionStatus.Completed
            ? Math.Max(0, session.Score) * 10
            : null;

        return Result.Success(new SubmitAnswerResultDto(
            session.Id,
            request.QuestionId,
            request.AnswerOptionId,
            evaluation.IsCorrect,
            evaluation.ExplanationVi,
            session.Score,
            session.Status,
            awardedCards,
            evaluation.CorrectAnswerOptionId,
            earnedXp));
    }
}
