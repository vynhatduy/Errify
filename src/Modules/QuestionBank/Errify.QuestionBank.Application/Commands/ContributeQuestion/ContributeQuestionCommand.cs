using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.ValueObjects;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Commands.ContributeQuestion;

public sealed record ContributeQuestionCommand(
    Guid ContributorUserId,
    string ContributorName,
    string Content,
    ContentLevel ContentLevel,
    string ExplanationVi,
    IReadOnlyList<AnswerOptionInput> AnswerOptions,
    IReadOnlyList<string> ErrorPatternCodes,
    string? ExternalKey = null) : IRequest<Result<AdminQuestionDto>>;

public sealed class ContributeQuestionCommandHandler
    : IRequestHandler<ContributeQuestionCommand, Result<AdminQuestionDto>>
{
    private readonly IQuestionRepository _repository;
    private readonly IQuestionBankUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public ContributeQuestionCommandHandler(
        IQuestionRepository repository,
        IQuestionBankUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AdminQuestionDto>> HandleAsync(
        ContributeQuestionCommand request,
        CancellationToken cancellationToken = default)
    {
        List<AnswerOption> options = QuestionMappings.ToDomainOptions(request.AnswerOptions);
        List<ErrorPatternCode> patterns = QuestionMappings.ToDomainPatterns(request.ErrorPatternCodes);
        DateTimeOffset now = _timeProvider.GetUtcNow();

        Question question = Question.CreateContribution(
            Guid.NewGuid(),
            request.Content,
            request.ContentLevel,
            request.ExplanationVi,
            options,
            patterns,
            request.ContributorUserId,
            request.ContributorName,
            now,
            request.ExternalKey);

        await _repository.AddAsync(question, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(question.ToAdminDto());
    }
}
