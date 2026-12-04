using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Application.Queries.ListAdminReflexQuestions;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Commands.CreateAdminReflexQuestion;

public sealed record CreateAdminReflexQuestionCommand(
    string SentenceTemplate,
    string BaseVerb,
    string CorrectAnswer,
    string SignalTag,
    string TenseGroup,
    string RuleVi,
    bool IsIrregular,
    string? ExternalKey = null) : IRequest<Result<AdminReflexQuestionDto>>;

public sealed class CreateAdminReflexQuestionCommandHandler
    : IRequestHandler<CreateAdminReflexQuestionCommand, Result<AdminReflexQuestionDto>>
{
    private readonly IReflexQuestionRepository _repository;
    private readonly IQuestionBankUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public CreateAdminReflexQuestionCommandHandler(
        IReflexQuestionRepository repository,
        IQuestionBankUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AdminReflexQuestionDto>> HandleAsync(
        CreateAdminReflexQuestionCommand request,
        CancellationToken cancellationToken = default)
    {
        if (!Enum.TryParse<ReflexTenseGroup>(request.TenseGroup?.Trim(), ignoreCase: true, out ReflexTenseGroup tenseGroup) ||
            !Enum.IsDefined(tenseGroup))
        {
            return Result.Failure<AdminReflexQuestionDto>(
                new Error(
                    "QuestionBank.InvalidReflexTenseGroup",
                    $"TenseGroup must be one of: {string.Join(", ", Enum.GetNames<ReflexTenseGroup>())}."));
        }

        bool duplicate = await _repository
            .ExistsDuplicateAsync(
                request.SentenceTemplate.Trim(),
                request.BaseVerb.Trim(),
                request.SignalTag.Trim(),
                excludeId: null,
                cancellationToken)
            .ConfigureAwait(false);

        if (duplicate)
        {
            return Result.Failure<AdminReflexQuestionDto>(
                new Error("QuestionBank.DuplicateReflexQuestion", "A reflex question with the same template, base verb, and signal tag already exists."));
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        var question = ReflexQuestion.Create(
            Guid.NewGuid(),
            request.SentenceTemplate,
            request.BaseVerb,
            request.CorrectAnswer,
            request.SignalTag,
            tenseGroup,
            request.RuleVi,
            request.IsIrregular,
            now,
            request.ExternalKey);

        await _repository.AddAsync(question, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(ListAdminReflexQuestionsQueryHandler.MapToDto(question));
    }
}
