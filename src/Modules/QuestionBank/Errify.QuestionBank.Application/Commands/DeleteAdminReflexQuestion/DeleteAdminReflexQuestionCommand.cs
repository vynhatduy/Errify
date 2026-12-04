using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Commands.DeleteAdminReflexQuestion;

public sealed record DeleteAdminReflexQuestionCommand(Guid Id) : IRequest<Result>;

public sealed class DeleteAdminReflexQuestionCommandHandler
    : IRequestHandler<DeleteAdminReflexQuestionCommand, Result>
{
    private readonly IReflexQuestionRepository _repository;
    private readonly IQuestionBankUnitOfWork _unitOfWork;

    public DeleteAdminReflexQuestionCommandHandler(
        IReflexQuestionRepository repository,
        IQuestionBankUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> HandleAsync(
        DeleteAdminReflexQuestionCommand request,
        CancellationToken cancellationToken = default)
    {
        ReflexQuestion? question = await _repository.GetByIdAsync(request.Id, cancellationToken).ConfigureAwait(false);
        if (question is null)
        {
            return Result.Failure(QuestionBankErrors.NotFound);
        }

        _repository.Remove(question);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success();
    }
}
