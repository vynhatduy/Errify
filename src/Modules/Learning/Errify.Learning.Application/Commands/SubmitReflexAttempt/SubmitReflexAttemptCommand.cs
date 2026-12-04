using Errify.Learning.Application.Abstractions;
using Errify.Learning.Application.Commands.StartReflexSession;
using Errify.Learning.Application.Models;
using Errify.Learning.Contracts;
using Errify.Learning.Domain.Entities;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Learning.Application.Commands.SubmitReflexAttempt;

public sealed record SubmitReflexAttemptCommand(
    Guid SessionId,
    Guid UserId,
    Guid QuestionId,
    string? SubmittedText,
    Guid? SubmittedOptionId,
    int? ResponseTimeMs = null) : IRequest<Result<ReflexAttemptResultDto>>;

public sealed class SubmitReflexAttemptCommandHandler
    : IRequestHandler<SubmitReflexAttemptCommand, Result<ReflexAttemptResultDto>>
{
    private readonly IReflexSessionRepository _repository;
    private readonly ILearningUnitOfWork _unitOfWork;
    private readonly IQuestionBankGateway _questionBankGateway;
    private readonly TimeProvider _timeProvider;

    public SubmitReflexAttemptCommandHandler(
        IReflexSessionRepository repository,
        ILearningUnitOfWork unitOfWork,
        IQuestionBankGateway questionBankGateway,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _questionBankGateway = questionBankGateway;
        _timeProvider = timeProvider;
    }

    public async Task<Result<ReflexAttemptResultDto>> HandleAsync(
        SubmitReflexAttemptCommand request,
        CancellationToken cancellationToken = default)
    {
        ReflexSession? session = await _repository
            .GetByIdAsync(request.SessionId, cancellationToken)
            .ConfigureAwait(false);

        if (session is null)
        {
            return Result.Failure<ReflexAttemptResultDto>(LearningErrors.SessionNotFound);
        }

        if (session.UserId != request.UserId)
        {
            return Result.Failure<ReflexAttemptResultDto>(LearningErrors.ForbiddenSessionAccess);
        }

        ReflexQuestionEvaluationContract? evaluation = await _questionBankGateway
            .EvaluateReflexAttemptAsync(
                request.QuestionId,
                request.SubmittedText,
                request.SubmittedOptionId,
                cancellationToken)
            .ConfigureAwait(false);

        if (evaluation is null)
        {
            return Result.Failure<ReflexAttemptResultDto>(LearningErrors.InvalidAnswerOption);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        ReflexAttemptOutcome outcome = session.RecordAttempt(
            request.QuestionId,
            evaluation.IsCorrect,
            now,
            request.ResponseTimeMs,
            promptSentence: null,
            evaluation.CorrectAnswer,
            evaluation.ExplanationVi);

        if (outcome.ShouldRecordFailure)
        {
            _unitOfWork.EnqueueIntegrationEvent(new QuestionFailedIntegrationEvent(
                Guid.NewGuid(),
                session.Id,
                session.UserId,
                request.QuestionId,
                request.SubmittedOptionId ?? Guid.Empty,
                evaluation.ErrorPatternCodes,
                now));
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ConcurrencyConflictException)
        {
            return Result.Failure<ReflexAttemptResultDto>(LearningErrors.ConcurrencyConflict);
        }

        ReflexItemDto? appendedReviewDto = outcome.AppendedReviewItem is { } rev
            ? new ReflexItemDto(
                rev.QuestionId,
                rev.PromptSentence ?? string.Empty,
                "A1",
                rev.SignalTag,
                rev.OrderIndex,
                rev.AttemptCount,
                rev.IsPassed,
                [],
                rev.Phase,
                rev.BaseVerb,
                rev.IsReviewItem)
            : null;

        ReflexSessionSummaryDto? summary = outcome.IsSessionCompleted
            ? StartReflexSessionCommandHandler.ComputeSummary(session)
            : null;

        return Result.Success(new ReflexAttemptResultDto(
            request.QuestionId,
            evaluation.IsCorrect,
            outcome.IsFirstAttempt,
            outcome.IsUnlockedNext,
            outcome.IsSessionCompleted,
            evaluation.CorrectAnswer,
            evaluation.ExplanationVi,
            session.Items.Count,
            session.Items.Count(static i => i.IsPassed),
            appendedReviewDto,
            summary));
    }
}
