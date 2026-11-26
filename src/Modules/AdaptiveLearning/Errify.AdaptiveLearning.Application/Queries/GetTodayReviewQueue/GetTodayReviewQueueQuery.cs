using Errify.AdaptiveLearning.Application.Abstractions;
using Errify.AdaptiveLearning.Application.Models;
using Errify.AdaptiveLearning.Domain.Entities;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.AdaptiveLearning.Application.Queries.GetTodayReviewQueue;

public sealed record GetTodayReviewQueueQuery(Guid UserId) : IRequest<Result<DailyReviewQueueDto>>;

public sealed class GetTodayReviewQueueQueryHandler
    : IRequestHandler<GetTodayReviewQueueQuery, Result<DailyReviewQueueDto>>
{
    private readonly IDailyReviewQueueRepository _repository;
    private readonly IQuestionBankGateway _questionBankGateway;
    private readonly TimeProvider _timeProvider;

    public GetTodayReviewQueueQueryHandler(
        IDailyReviewQueueRepository repository,
        IQuestionBankGateway questionBankGateway,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _questionBankGateway = questionBankGateway;
        _timeProvider = timeProvider;
    }

    public async Task<Result<DailyReviewQueueDto>> HandleAsync(
        GetTodayReviewQueueQuery request,
        CancellationToken cancellationToken = default)
    {
        DateOnly today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);

        DailyReviewQueue? queue = await _repository
            .GetByUserAndDateAsync(request.UserId, today, cancellationToken)
            .ConfigureAwait(false);

        if (queue is null)
        {
            return Result.Failure<DailyReviewQueueDto>(AdaptiveLearningErrors.QueueNotFoundForToday);
        }

        List<Guid> questionIds = queue.Items
            .Select(static i => i.QuestionId)
            .ToList();

        IReadOnlyDictionary<Guid, QuestionPromptContract> promptsById = await _questionBankGateway
            .GetPromptsByIdsAsync(questionIds, cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(queue.ToDto(promptsById));
    }
}
