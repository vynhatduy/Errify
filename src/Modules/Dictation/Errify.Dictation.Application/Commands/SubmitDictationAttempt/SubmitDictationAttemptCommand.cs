using Errify.Dictation.Application.Abstractions;
using Errify.Dictation.Application.Models;
using Errify.Dictation.Application.Services;
using Errify.Dictation.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Dictation.Application.Commands.SubmitDictationAttempt;

public sealed record SubmitDictationAttemptCommand(
    Guid UserId,
    Guid ItemId,
    string SubmittedText) : IRequest<Result<DictationEvaluationResultDto>>;

public sealed class SubmitDictationAttemptCommandHandler(
    IDictationRepository repository,
    IDictationUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IRequestHandler<SubmitDictationAttemptCommand, Result<DictationEvaluationResultDto>>
{
    public async Task<Result<DictationEvaluationResultDto>> HandleAsync(
        SubmitDictationAttemptCommand request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.SubmittedText))
        {
            return Result.Failure<DictationEvaluationResultDto>(DictationErrors.EmptySubmittedText);
        }

        DictationItem? item = await repository.GetItemByIdAsync(request.ItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<DictationEvaluationResultDto>(DictationErrors.ItemNotFound);
        }

        DictationEvaluationResultDto evaluation = DictationDiffEvaluator.Evaluate(
            item.Id,
            item.Transcript,
            request.SubmittedText);

        var attempt = DictationAttempt.Create(
            request.UserId,
            item.Id,
            evaluation.SubmittedText,
            evaluation.AccuracyPercent,
            evaluation.MatchedWords,
            evaluation.TotalExpectedWords,
            timeProvider.GetUtcNow());

        await repository.AddAttemptAsync(attempt, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(evaluation);
    }
}
