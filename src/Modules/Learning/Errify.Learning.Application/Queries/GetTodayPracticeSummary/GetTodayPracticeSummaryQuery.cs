using Errify.Learning.Application.Abstractions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Learning.Application.Queries.GetTodayPracticeSummary;

public sealed record TodayPracticeSummaryDto(
    int CompletedSessionsCount,
    int QuestionsAnswered,
    int CorrectAnswers,
    int EarnedXp);

public sealed record GetTodayPracticeSummaryQuery(Guid UserId)
    : IRequest<Result<TodayPracticeSummaryDto>>;

public sealed class GetTodayPracticeSummaryQueryHandler
    : IRequestHandler<GetTodayPracticeSummaryQuery, Result<TodayPracticeSummaryDto>>
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private readonly ILearningSessionRepository _repository;
    private readonly TimeProvider _timeProvider;

    public GetTodayPracticeSummaryQueryHandler(
        ILearningSessionRepository repository,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task<Result<TodayPracticeSummaryDto>> HandleAsync(
        GetTodayPracticeSummaryQuery request,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset vnNow = _timeProvider.GetUtcNow().ToOffset(VietnamOffset);
        DateTimeOffset startOfDayVn = new(vnNow.Date, VietnamOffset);
        DateTimeOffset startUtc = startOfDayVn.ToUniversalTime();
        DateTimeOffset endUtc = startOfDayVn.AddDays(1).ToUniversalTime();

        TodayPracticeStats stats = await _repository
            .GetTodayPracticeStatsAsync(request.UserId, startUtc, endUtc, cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(new TodayPracticeSummaryDto(
            stats.CompletedSessionsCount,
            stats.QuestionsAnswered,
            stats.CorrectAnswers,
            stats.EarnedXp));
    }
}
