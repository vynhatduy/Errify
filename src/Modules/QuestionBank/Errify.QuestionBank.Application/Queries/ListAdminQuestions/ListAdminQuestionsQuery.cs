using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Queries.ListAdminQuestions;

public sealed record ListAdminQuestionsQuery(int Skip = 0, int Take = 50)
    : IRequest<Result<IReadOnlyList<AdminQuestionDto>>>;

public sealed class ListAdminQuestionsQueryHandler
    : IRequestHandler<ListAdminQuestionsQuery, Result<IReadOnlyList<AdminQuestionDto>>>
{
    private readonly IQuestionRepository _repository;

    public ListAdminQuestionsQueryHandler(IQuestionRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<IReadOnlyList<AdminQuestionDto>>> HandleAsync(
        ListAdminQuestionsQuery request,
        CancellationToken cancellationToken = default)
    {
        int skip = Math.Max(0, request.Skip);
        int take = Math.Clamp(request.Take, 1, 200);

        IReadOnlyList<Question> questions = await _repository
            .ListAsync(skip, take, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<AdminQuestionDto> dtos = questions
            .Select(static q => q.ToAdminDto())
            .ToList();

        return Result.Success(dtos);
    }
}
