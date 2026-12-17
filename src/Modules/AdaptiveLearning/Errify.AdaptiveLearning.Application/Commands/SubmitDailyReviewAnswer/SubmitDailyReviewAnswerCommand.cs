using Errify.AdaptiveLearning.Application.Abstractions;
using Errify.AdaptiveLearning.Application.Models;
using Errify.AdaptiveLearning.Domain.Entities;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.AdaptiveLearning.Application.Commands.SubmitDailyReviewAnswer;

public sealed record SubmitDailyReviewAnswerCommand(
    Guid UserId,
    Guid QueueId,
    Guid ItemId,
    Guid SubmittedOptionId) : IRequest<Result<SubmitDailyReviewAnswerResultDto>>;

public sealed class SubmitDailyReviewAnswerCommandHandler
    : IRequestHandler<SubmitDailyReviewAnswerCommand, Result<SubmitDailyReviewAnswerResultDto>>
{
    private readonly IDailyReviewQueueRepository _repository;
    private readonly IQuestionBankGateway _questionBankGateway;
    private readonly IAdaptiveLearningUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public SubmitDailyReviewAnswerCommandHandler(
        IDailyReviewQueueRepository repository,
        IQuestionBankGateway questionBankGateway,
        IAdaptiveLearningUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _questionBankGateway = questionBankGateway;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<SubmitDailyReviewAnswerResultDto>> HandleAsync(
        SubmitDailyReviewAnswerCommand request,
        CancellationToken cancellationToken = default)
    {
        DailyReviewQueue? queue = await _repository
            .GetByIdForUserAsync(request.QueueId, request.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (queue is null)
        {
            return Result.Failure<SubmitDailyReviewAnswerResultDto>(AdaptiveLearningErrors.QueueNotFoundForToday);
        }

        ReviewItem? item = queue.Items.FirstOrDefault(i => i.Id == request.ItemId);
        if (item is null)
        {
            return Result.Failure<SubmitDailyReviewAnswerResultDto>(AdaptiveLearningErrors.ReviewItemNotFound);
        }

        QuestionEvaluationContract? evaluation = await _questionBankGateway
            .EvaluateAnswerAsync(item.QuestionId, request.SubmittedOptionId, cancellationToken)
            .ConfigureAwait(false);

        if (evaluation is null)
        {
            return Result.Failure<SubmitDailyReviewAnswerResultDto>(AdaptiveLearningErrors.QuestionEvaluationFailed);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        (_, bool justCompleted) = queue.SubmitItemAnswer(
            item.Id,
            request.SubmittedOptionId,
            evaluation.IsCorrect,
            now);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        int answeredCount = queue.Items.Count(static i => i.IsAnswered);
        return Result.Success(new SubmitDailyReviewAnswerResultDto(
            queue.Id,
            item.Id,
            item.QuestionId,
            request.SubmittedOptionId,
            evaluation.CorrectAnswerOptionId ?? Guid.Empty,
            evaluation.IsCorrect,
            evaluation.ExplanationVi,
            queue.Status,
            answeredCount,
            queue.Items.Count,
            justCompleted,
            now));
    }
}
