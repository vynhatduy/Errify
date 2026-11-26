using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.ValueObjects;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.QuestionBank.Application.Commands.GenerateQuestions;

public sealed record GenerateQuestionsCommand(
    string ErrorPatternCode,
    ContentLevel ContentLevel,
    int Count = 3,
    string? Topic = null,
    bool Persist = true) : IRequest<Result<GenerateQuestionsResultDto>>;

public sealed class GenerateQuestionsCommandHandler
    : IRequestHandler<GenerateQuestionsCommand, Result<GenerateQuestionsResultDto>>
{
    private const int MinGenerateCount = 1;
    private const int MaxGenerateCount = 20;

    private readonly IAiQuestionGenerator _aiGenerator;
    private readonly IQuestionRepository _repository;
    private readonly IQuestionBankUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public GenerateQuestionsCommandHandler(
        IAiQuestionGenerator aiGenerator,
        IQuestionRepository repository,
        IQuestionBankUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _aiGenerator = aiGenerator;
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<GenerateQuestionsResultDto>> HandleAsync(
        GenerateQuestionsCommand request,
        CancellationToken cancellationToken = default)
    {
        if (request.Count < MinGenerateCount || request.Count > MaxGenerateCount)
        {
            return Result.Failure<GenerateQuestionsResultDto>(QuestionBankErrors.InvalidGenerateCount);
        }

        ErrorPatternCode patternCode = ErrorPatternCode.Create(request.ErrorPatternCode);

        IReadOnlyList<GeneratedQuestionDraft> drafts = await _aiGenerator.GenerateAsync(
            new AiQuestionGenerationRequest(
                patternCode.Value,
                request.ContentLevel,
                request.Count,
                request.Topic),
            cancellationToken).ConfigureAwait(false);

        DateTimeOffset now = _timeProvider.GetUtcNow();
        var questions = new List<Question>(drafts.Count);

        foreach (GeneratedQuestionDraft draft in drafts)
        {
            Question question = Question.Create(
                Guid.NewGuid(),
                draft.Content,
                draft.ContentLevel,
                draft.ExplanationVi,
                QuestionSource.AiGenerated,
                QuestionMappings.ToDomainOptions(draft.AnswerOptions),
                QuestionMappings.ToDomainPatterns(draft.ErrorPatternCodes),
                now);

            questions.Add(question);
        }

        if (request.Persist && questions.Count > 0)
        {
            await _repository.AddRangeAsync(questions, cancellationToken).ConfigureAwait(false);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        List<AdminQuestionDto> dtos = questions
            .Select(static q => q.ToAdminDto())
            .ToList();

        return Result.Success(new GenerateQuestionsResultDto(_aiGenerator.ProviderName, request.Persist, dtos));
    }
}
