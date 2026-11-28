using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Queries.ListMyContributions;

public sealed record ListMyContributionsQuery(
    Guid ContributorUserId,
    int Skip = 0,
    int Take = 50) : IRequest<Result<IReadOnlyList<AdminQuestionDto>>>;

public sealed class ListMyContributionsQueryHandler
    : IRequestHandler<ListMyContributionsQuery, Result<IReadOnlyList<AdminQuestionDto>>>
{
    private readonly IQuestionRepository _repository;

    public ListMyContributionsQueryHandler(IQuestionRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<IReadOnlyList<AdminQuestionDto>>> HandleAsync(
        ListMyContributionsQuery request,
        CancellationToken cancellationToken = default)
    {
        int skip = Math.Max(0, request.Skip);
        int take = Math.Clamp(request.Take, 1, 100);

        IReadOnlyList<Question> items = await _repository
            .ListByContributorAsync(request.ContributorUserId, skip, take, cancellationToken)
            .ConfigureAwait(false);

        List<AdminQuestionDto> dtos = items.Select(static q => q.ToAdminDto()).ToList();
        return Result.Success<IReadOnlyList<AdminQuestionDto>>(dtos);
    }
}
