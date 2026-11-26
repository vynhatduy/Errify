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

    public SubmitAnswerCommandHandler(
        ILearningSessionRepository repository,
        ILearningUnitOfWork unitOfWork,
        IQuestionBankGateway questionBankGateway,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _questionBankGateway = questionBankGateway;
        _timeProvider = timeProvider;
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

        return Result.Success(new SubmitAnswerResultDto(
            session.Id,
            request.QuestionId,
            request.AnswerOptionId,
            evaluation.IsCorrect,
            evaluation.ExplanationVi,
            session.Score,
            session.Status));
    }
}
