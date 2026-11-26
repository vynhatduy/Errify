using Errify.Learning.Application.Abstractions;
using Errify.Learning.Application.Models;
using Errify.Learning.Domain.Entities;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Learning.Application.Queries.GetLearningSession;

public sealed record GetLearningSessionQuery(Guid SessionId, Guid UserId)
    : IRequest<Result<LearningSessionDto>>;

public sealed class GetLearningSessionQueryHandler
    : IRequestHandler<GetLearningSessionQuery, Result<LearningSessionDto>>
{
    private readonly ILearningSessionRepository _repository;
    private readonly IQuestionBankGateway _questionBankGateway;

    public GetLearningSessionQueryHandler(
        ILearningSessionRepository repository,
        IQuestionBankGateway questionBankGateway)
    {
        _repository = repository;
        _questionBankGateway = questionBankGateway;
    }

    public async Task<Result<LearningSessionDto>> HandleAsync(
        GetLearningSessionQuery request,
        CancellationToken cancellationToken = default)
    {
        LearningSession? session = await _repository
            .GetByIdReadOnlyAsync(request.SessionId, cancellationToken)
            .ConfigureAwait(false);

        if (session is null)
        {
            return Result.Failure<LearningSessionDto>(LearningErrors.SessionNotFound);
        }

        if (session.UserId != request.UserId)
        {
            return Result.Failure<LearningSessionDto>(LearningErrors.ForbiddenSessionAccess);
        }

        List<Guid> questionIds = session.Questions
            .Select(static q => q.QuestionId)
            .ToList();

        IReadOnlyDictionary<Guid, QuestionPromptContract> promptsById = await _questionBankGateway
            .GetPromptsByIdsAsync(questionIds, cancellationToken)
            .ConfigureAwait(false);

        return Result.Success(session.ToDto(promptsById));
    }
}
