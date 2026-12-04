using Errify.Learning.Application.Abstractions;
using Errify.Learning.Application.Commands.StartReflexSession;
using Errify.Learning.Application.Models;
using Errify.Learning.Domain.Entities;
using Errify.QuestionBank.Contracts;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Learning.Application.Queries.GetReflexSession;

public sealed record GetReflexSessionQuery(Guid SessionId, Guid UserId) : IRequest<Result<ReflexSessionDto>>;

public sealed class GetReflexSessionQueryHandler
    : IRequestHandler<GetReflexSessionQuery, Result<ReflexSessionDto>>
{
    private readonly IReflexSessionRepository _repository;
    private readonly IQuestionBankGateway _questionBankGateway;

    public GetReflexSessionQueryHandler(
        IReflexSessionRepository repository,
        IQuestionBankGateway questionBankGateway)
    {
        _repository = repository;
        _questionBankGateway = questionBankGateway;
    }

    public async Task<Result<ReflexSessionDto>> HandleAsync(
        GetReflexSessionQuery request,
        CancellationToken cancellationToken = default)
    {
        ReflexSession? session = await _repository
            .GetByIdAsync(request.SessionId, cancellationToken)
            .ConfigureAwait(false);

        if (session is null)
        {
            return Result.Failure<ReflexSessionDto>(LearningErrors.SessionNotFound);
        }

        if (session.UserId != request.UserId)
        {
            return Result.Failure<ReflexSessionDto>(LearningErrors.ForbiddenSessionAccess);
        }

        Guid[] questionIds = session.Items.Select(static i => i.QuestionId).ToArray();
        IReadOnlyDictionary<Guid, QuestionPromptContract> prompts = await _questionBankGateway
            .GetPromptsByIdsAsync(questionIds, cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, ReflexQuestionPromptContract> reflexMap = prompts.ToDictionary(
            static kvp => kvp.Key,
            kvp =>
            {
                string tag = session.Items.FirstOrDefault(i => i.QuestionId == kvp.Key)?.SignalTag ?? "general";
                return new ReflexQuestionPromptContract(
                    kvp.Value.QuestionId,
                    kvp.Value.Content,
                    kvp.Value.ContentLevel,
                    tag,
                    kvp.Value.Options);
            });

        return Result.Success(StartReflexSessionCommandHandler.MapToDto(session, reflexMap));
    }
}
