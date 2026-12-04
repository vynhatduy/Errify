using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Application.Queries.ListAdminReflexQuestions;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Commands.UpdateAdminReflexQuestion;

public sealed record UpdateAdminReflexQuestionCommand(
    Guid Id,
    string SentenceTemplate,
    string BaseVerb,
    string CorrectAnswer,
    string SignalTag,
    string TenseGroup,
    string RuleVi,
    bool IsIrregular,
    string? ExternalKey = null) : IRequest<Result<AdminReflexQuestionDto>>;

public sealed class UpdateAdminReflexQuestionCommandHandler
    : IRequestHandler<UpdateAdminReflexQuestionCommand, Result<AdminReflexQuestionDto>>
{
    private readonly IReflexQuestionRepository _repository;
    private readonly IQuestionBankUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public UpdateAdminReflexQuestionCommandHandler(
        IReflexQuestionRepository repository,
        IQuestionBankUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AdminReflexQuestionDto>> HandleAsync(
        UpdateAdminReflexQuestionCommand request,
        CancellationToken cancellationToken = default)
    {
        ReflexQuestion? question = await _repository.GetByIdAsync(request.Id, cancellationToken).ConfigureAwait(false);
        if (question is null)
        {
            return Result.Failure<AdminReflexQuestionDto>(QuestionBankErrors.NotFound);
        }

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
                excludeId: request.Id,
                cancellationToken)
            .ConfigureAwait(false);

        if (duplicate)
        {
            return Result.Failure<AdminReflexQuestionDto>(
                new Error("QuestionBank.DuplicateReflexQuestion", "Another reflex question with the same template, base verb, and signal tag already exists."));
        }

        question.Update(
            request.SentenceTemplate,
            request.BaseVerb,
            request.CorrectAnswer,
            request.SignalTag,
            tenseGroup,
            request.RuleVi,
            request.IsIrregular,
            _timeProvider.GetUtcNow(),
            request.ExternalKey);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(ListAdminReflexQuestionsQueryHandler.MapToDto(question));
    }
}
