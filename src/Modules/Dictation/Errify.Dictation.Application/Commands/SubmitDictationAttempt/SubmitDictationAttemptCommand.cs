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
    string SubmittedText,
    bool AllowUnpublished = false) : IRequest<Result<DictationEvaluationResultDto>>;

public sealed class SubmitDictationAttemptCommandHandler(
    IDictationRepository repository,
    IDictationUnitOfWork unitOfWork,
    TimeProvider timeProvider) : IRequestHandler<SubmitDictationAttemptCommand, Result<DictationEvaluationResultDto>>
{
    public const int MaxSubmittedTextLength = 5000;

    public async Task<Result<DictationEvaluationResultDto>> HandleAsync(
        SubmitDictationAttemptCommand request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.SubmittedText))
        {
            return Result.Failure<DictationEvaluationResultDto>(DictationErrors.EmptySubmittedText);
        }

        if (request.SubmittedText.Length > MaxSubmittedTextLength)
        {
            return Result.Failure<DictationEvaluationResultDto>(
                new Error("Dictation.SubmittedTextTooLong", $"Nội dung bài làm không được vượt quá {MaxSubmittedTextLength} ký tự."));
        }

        DictationItem? item = await repository.GetItemByIdAsync(request.ItemId, cancellationToken);
        if (item is null)
        {
            return Result.Failure<DictationEvaluationResultDto>(DictationErrors.ItemNotFound);
        }

        if (!request.AllowUnpublished)
        {
            DictationPack? pack = await repository.GetPackByIdAsync(item.PackId, cancellationToken);
            if (pack is not null && !pack.IsPublished)
            {
                return Result.Failure<DictationEvaluationResultDto>(DictationErrors.ItemNotFound);
            }
        }

        DictationEvaluationResultDto evaluation = DictationDiffEvaluator.Evaluate(
            item.Id,
            item.Transcript,
            request.SubmittedText);

        IReadOnlyDictionary<Guid, (int? BestAccuracy, int AttemptCount)>? existingStats =
            await repository.GetUserItemStatsAsync(request.UserId, [item.Id], cancellationToken);
        int? previousBest = existingStats is not null &&
                            existingStats.TryGetValue(item.Id, out (int? BestAccuracy, int AttemptCount) stat)
            ? stat.BestAccuracy
            : null;
        int earnedXp = evaluation.AccuracyPercent >= 90 && (!previousBest.HasValue || previousBest.Value < 90)
            ? 5
            : 0;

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

        return Result.Success(evaluation with { EarnedXp = earnedXp });
    }
}
