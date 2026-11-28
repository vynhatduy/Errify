using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Commands.UpdateQuestion;

public sealed record UpdateQuestionCommand(
    Guid QuestionId,
    string Content,
    ContentLevel ContentLevel,
    string ExplanationVi,
    IReadOnlyList<AnswerOptionInput> AnswerOptions,
    IReadOnlyList<string> ErrorPatternCodes) : IRequest<Result<AdminQuestionDto>>;

public sealed class UpdateQuestionCommandHandler
    : IRequestHandler<UpdateQuestionCommand, Result<AdminQuestionDto>>
{
    private readonly IQuestionRepository _repository;
    private readonly IQuestionBankUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public UpdateQuestionCommandHandler(
        IQuestionRepository repository,
        IQuestionBankUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AdminQuestionDto>> HandleAsync(
        UpdateQuestionCommand request,
        CancellationToken cancellationToken = default)
    {
        Question? question = await _repository.GetByIdAsync(request.QuestionId, cancellationToken)
            .ConfigureAwait(false);

        if (question is null)
        {
            return Result.Failure<AdminQuestionDto>(QuestionBankErrors.NotFound);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();

        question.UpdateContent(
            request.Content,
            request.ContentLevel,
            request.ExplanationVi,
            QuestionMappings.ToDomainOptions(request.AnswerOptions),
            QuestionMappings.ToDomainPatterns(request.ErrorPatternCodes),
            now);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(question.ToAdminDto());
    }
}
