using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Commands.CreateQuestion;

public sealed record CreateQuestionCommand(
    string Content,
    ContentLevel ContentLevel,
    string ExplanationVi,
    IReadOnlyList<AnswerOptionInput> AnswerOptions,
    IReadOnlyList<string> ErrorPatternCodes,
    string? ExternalKey = null) : IRequest<Result<AdminQuestionDto>>;

public sealed class CreateQuestionCommandHandler
    : IRequestHandler<CreateQuestionCommand, Result<AdminQuestionDto>>
{
    private readonly IQuestionRepository _repository;
    private readonly IQuestionBankUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public CreateQuestionCommandHandler(
        IQuestionRepository repository,
        IQuestionBankUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AdminQuestionDto>> HandleAsync(
        CreateQuestionCommand request,
        CancellationToken cancellationToken = default)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();

        Question question = Question.Create(
            Guid.NewGuid(),
            request.Content,
            request.ContentLevel,
            request.ExplanationVi,
            QuestionSource.Manual,
            QuestionMappings.ToDomainOptions(request.AnswerOptions),
            QuestionMappings.ToDomainPatterns(request.ErrorPatternCodes),
            now,
            request.ExternalKey);

        await _repository.AddAsync(question, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(question.ToAdminDto());
    }
}
