using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Commands.DeleteQuestion;

public sealed record DeleteQuestionCommand(Guid QuestionId) : IRequest<Result>;

public sealed class DeleteQuestionCommandHandler : IRequestHandler<DeleteQuestionCommand, Result>
{
    private readonly IQuestionRepository _repository;
    private readonly IQuestionBankUnitOfWork _unitOfWork;

    public DeleteQuestionCommandHandler(
        IQuestionRepository repository,
        IQuestionBankUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> HandleAsync(
        DeleteQuestionCommand request,
        CancellationToken cancellationToken = default)
    {
        Question? question = await _repository.GetByIdAsync(request.QuestionId, cancellationToken)
            .ConfigureAwait(false);

        if (question is null)
        {
            return Result.Failure(QuestionBankErrors.NotFound);
        }

        _repository.Remove(question);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
