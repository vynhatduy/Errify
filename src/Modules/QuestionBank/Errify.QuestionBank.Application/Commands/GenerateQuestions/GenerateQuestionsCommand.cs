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
    bool Persist = true,
    IReadOnlyList<string>? ErrorPatternCodes = null) : IRequest<Result<GenerateQuestionsResultDto>>;

public sealed class GenerateQuestionsCommandHandler
    : IRequestHandler<GenerateQuestionsCommand, Result<GenerateQuestionsResultDto>>
{
    private const int MinGenerateCount = 1;
    private const int MaxGenerateCount = 100;
    private const int MaxBatchSizePerLlmCall = 15;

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

        List<ErrorPatternCode> targetPatterns = ResolvePatterns(request);
        if (targetPatterns.Count == 0)
        {
            return Result.Failure<GenerateQuestionsResultDto>(QuestionBankErrors.MissingErrorPattern);
        }

        List<(ErrorPatternCode Pattern, int BatchCount)> batches = BuildGenerationBatches(targetPatterns, request.Count);

        var allDrafts = new List<GeneratedQuestionDraft>(request.Count);
        var seenContents = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach ((ErrorPatternCode pattern, int batchCount) in batches)
        {
            IReadOnlyList<GeneratedQuestionDraft> batchDrafts = await _aiGenerator.GenerateAsync(
                new AiQuestionGenerationRequest(
                    pattern.Value,
                    request.ContentLevel,
                    batchCount,
                    request.Topic),
                cancellationToken).ConfigureAwait(false);

            foreach (GeneratedQuestionDraft draft in batchDrafts)
            {
                string trimmedContent = draft.Content?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(trimmedContent))
                {
                    continue;
                }

                if (seenContents.Add(trimmedContent))
                {
                    allDrafts.Add(draft);
                }
                else
                {
                    // Avoid duplicate stems across batches when Fake AI or LLM repeats templates
                    string uniqueContent = $"{trimmedContent} (#{allDrafts.Count + 1})";
                    seenContents.Add(uniqueContent);
                    allDrafts.Add(draft with { Content = uniqueContent });
                }
            }
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        var questions = new List<Question>(allDrafts.Count);

        foreach (GeneratedQuestionDraft draft in allDrafts)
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

    private static List<ErrorPatternCode> ResolvePatterns(GenerateQuestionsCommand request)
    {
        var raw = new List<string>();
        if (request.ErrorPatternCodes is { Count: > 0 })
        {
            raw.AddRange(request.ErrorPatternCodes.Where(static c => !string.IsNullOrWhiteSpace(c)));
        }

        if (raw.Count == 0 && !string.IsNullOrWhiteSpace(request.ErrorPatternCode))
        {
            raw.Add(request.ErrorPatternCode);
        }

        return raw
            .Select(ErrorPatternCode.Create)
            .Distinct()
            .ToList();
    }

    private static List<(ErrorPatternCode Pattern, int BatchCount)> BuildGenerationBatches(
        List<ErrorPatternCode> patterns,
        int totalCount)
    {
        var batches = new List<(ErrorPatternCode Pattern, int BatchCount)>();
        int patternCount = patterns.Count;
        int basePerPattern = totalCount / patternCount;
        int remainder = totalCount % patternCount;

        for (int i = 0; i < patternCount; i++)
        {
            int countForPattern = basePerPattern + (i < remainder ? 1 : 0);
            if (countForPattern <= 0)
            {
                continue;
            }

            int remaining = countForPattern;
            while (remaining > 0)
            {
                int chunk = Math.Min(remaining, MaxBatchSizePerLlmCall);
                batches.Add((patterns[i], chunk));
                remaining -= chunk;
            }
        }

        return batches;
    }
}
