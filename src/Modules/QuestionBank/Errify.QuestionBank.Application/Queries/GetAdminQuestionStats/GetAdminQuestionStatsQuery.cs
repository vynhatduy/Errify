using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Queries.GetAdminQuestionStats;

public sealed record GetAdminQuestionStatsQuery : IRequest<Result<AdminQuestionStatsDto>>;

public sealed class GetAdminQuestionStatsQueryHandler
    : IRequestHandler<GetAdminQuestionStatsQuery, Result<AdminQuestionStatsDto>>
{
    private readonly IQuestionRepository _repository;

    public GetAdminQuestionStatsQueryHandler(IQuestionRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<AdminQuestionStatsDto>> HandleAsync(
        GetAdminQuestionStatsQuery request,
        CancellationToken cancellationToken = default)
    {
        AdminQuestionStatsDto stats = await _repository.GetStatsAsync(cancellationToken).ConfigureAwait(false);
        return Result.Success(stats);
    }
}
