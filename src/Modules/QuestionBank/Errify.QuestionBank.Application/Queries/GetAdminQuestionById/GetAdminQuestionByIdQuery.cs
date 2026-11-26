using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Queries.GetAdminQuestionById;

public sealed record GetAdminQuestionByIdQuery(Guid QuestionId) : IRequest<Result<AdminQuestionDto>>;

public sealed class GetAdminQuestionByIdQueryHandler
    : IRequestHandler<GetAdminQuestionByIdQuery, Result<AdminQuestionDto>>
{
    private readonly IQuestionRepository _repository;

    public GetAdminQuestionByIdQueryHandler(IQuestionRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<AdminQuestionDto>> HandleAsync(
        GetAdminQuestionByIdQuery request,
        CancellationToken cancellationToken = default)
    {
        Question? question = await _repository
            .GetByIdAsync(request.QuestionId, cancellationToken)
            .ConfigureAwait(false);

        if (question is null)
        {
            return Result.Failure<AdminQuestionDto>(QuestionBankErrors.NotFound);
        }

        return Result.Success(question.ToAdminDto());
    }
}
