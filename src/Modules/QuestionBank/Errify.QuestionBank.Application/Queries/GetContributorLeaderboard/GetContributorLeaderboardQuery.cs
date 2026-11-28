using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Queries.GetContributorLeaderboard;

public sealed record GetContributorLeaderboardQuery(int Top = 50) : IRequest<Result<ContributorLeaderboardDto>>;

public sealed class GetContributorLeaderboardQueryHandler
    : IRequestHandler<GetContributorLeaderboardQuery, Result<ContributorLeaderboardDto>>
{
    private readonly IQuestionRepository _repository;

    public GetContributorLeaderboardQueryHandler(IQuestionRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<ContributorLeaderboardDto>> HandleAsync(
        GetContributorLeaderboardQuery request,
        CancellationToken cancellationToken = default)
    {
        int top = Math.Clamp(request.Top, 1, 100);
        ContributorLeaderboardDto leaderboard = await _repository
            .GetContributorLeaderboardAsync(top, cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(leaderboard);
    }
}
