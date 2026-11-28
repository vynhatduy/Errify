using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Commands.RejectQuestion;

public sealed record RejectQuestionCommand(
    Guid QuestionId,
    Guid ReviewerUserId,
    string? Reason) : IRequest<Result<AdminQuestionDto>>;

public sealed class RejectQuestionCommandHandler
    : IRequestHandler<RejectQuestionCommand, Result<AdminQuestionDto>>
{
    private readonly IQuestionRepository _repository;
    private readonly IQuestionBankUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public RejectQuestionCommandHandler(
        IQuestionRepository repository,
        IQuestionBankUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AdminQuestionDto>> HandleAsync(
        RejectQuestionCommand request,
        CancellationToken cancellationToken = default)
    {
        Question? question = await _repository.GetByIdAsync(request.QuestionId, cancellationToken)
            .ConfigureAwait(false);

        if (question is null)
        {
            return Result.Failure<AdminQuestionDto>(QuestionBankErrors.NotFound);
        }

        question.Reject(request.ReviewerUserId, request.Reason, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(question.ToAdminDto());
    }
}
