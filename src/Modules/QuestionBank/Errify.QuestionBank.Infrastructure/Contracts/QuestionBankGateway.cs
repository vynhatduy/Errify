using Errify.QuestionBank.Contracts;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Infrastructure.Persistence;
using Errify.SharedKernel.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace Errify.QuestionBank.Infrastructure.Contracts;

public sealed class QuestionBankGateway : IQuestionBankGateway
{
    private readonly QuestionBankDbContext _dbContext;
    private readonly IRandom _random;

    public QuestionBankGateway(QuestionBankDbContext dbContext, IRandom random)
    {
        _dbContext = dbContext;
        _random = random;
    }

    public async Task<IReadOnlyList<QuestionPromptContract>> GetRandomQuestionsAsync(
        int count,
        string? contentLevel = null,
        CancellationToken cancellationToken = default)
    {
        if (count <= 0)
        {
            return [];
        }

        IQueryable<Question> query = _dbContext.Questions
            .AsNoTracking()
            .Where(static q => q.ApprovalStatus == QuestionApprovalStatus.Approved);

        if (!string.IsNullOrWhiteSpace(contentLevel))
        {
            if (!Enum.TryParse<ContentLevel>(contentLevel.Trim(), ignoreCase: true, out ContentLevel parsedLevel) ||
                !Enum.IsDefined(parsedLevel))
            {
                return [];
            }

            query = query.Where(q => q.ContentLevel == parsedLevel);
        }

        return await SelectRandomPromptsAsync(query, count, cancellationToken).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<QuestionPromptContract>> GetRandomQuestionsByPatternAsync(
        string errorPatternCode,
        int count,
        IReadOnlyCollection<Guid>? excludeQuestionIds = null,
        CancellationToken cancellationToken = default)
    {
        if (count <= 0 || string.IsNullOrWhiteSpace(errorPatternCode))
        {
            return [];
        }

        string normalizedCode = errorPatternCode.Trim();
        IQueryable<Question> query = _dbContext.Questions
            .AsNoTracking()
            .Where(static q => q.ApprovalStatus == QuestionApprovalStatus.Approved)
            .Where(q => q.ErrorPatternCodes.Any(p => p.Value == normalizedCode));

        if (excludeQuestionIds is { Count: > 0 })
        {
            query = query.Where(q => !excludeQuestionIds.Contains(q.Id));
        }

        return await SelectRandomPromptsAsync(query, count, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<QuestionPromptContract>> SelectRandomPromptsAsync(
        IQueryable<Question> query,
        int count,
        CancellationToken cancellationToken)
    {
        List<Guid> candidateIds = await query
            .OrderBy(static q => q.Id)
            .Select(static q => q.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (candidateIds.Count == 0)
        {
            return [];
        }

        // Fisher-Yates shuffle using injected IRandom for INV-10 determinism
        for (int i = candidateIds.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            (candidateIds[i], candidateIds[j]) = (candidateIds[j], candidateIds[i]);
        }

        List<Guid> selectedIds = candidateIds.Take(count).ToList();
        List<Question> selectedQuestions = await _dbContext.Questions
            .AsNoTracking()
            .Where(q => selectedIds.Contains(q.Id))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, Question> byId = selectedQuestions.ToDictionary(static q => q.Id);
        var prompts = new List<QuestionPromptContract>(selectedIds.Count);
        foreach (Guid id in selectedIds)
        {
            if (byId.TryGetValue(id, out Question? question))
            {
                prompts.Add(ToPromptContract(question));
            }
        }

        return prompts;
    }

    public async Task<IReadOnlyDictionary<Guid, QuestionPromptContract>> GetPromptsByIdsAsync(
        IReadOnlyCollection<Guid> questionIds,
        CancellationToken cancellationToken = default)
    {
        if (questionIds.Count == 0)
        {
            return new Dictionary<Guid, QuestionPromptContract>();
        }

        List<Question> questions = await _dbContext.Questions
            .AsNoTracking()
            .Where(q => questionIds.Contains(q.Id))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return questions.ToDictionary(static q => q.Id, ToPromptContract);
    }

    public async Task<QuestionEvaluationContract?> EvaluateAnswerAsync(
        Guid questionId,
        Guid submittedAnswerOptionId,
        CancellationToken cancellationToken = default)
    {
        Question? question = await _dbContext.Questions
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.Id == questionId, cancellationToken)
            .ConfigureAwait(false);

        if (question is null)
        {
            return null;
        }

        AnswerOption? submittedOption = question.AnswerOptions
            .FirstOrDefault(o => o.Id == submittedAnswerOptionId);

        if (submittedOption is null)
        {
            return null;
        }

        List<string> patternCodes = question.ErrorPatternCodes
            .Select(static p => p.Value)
            .ToList();

        return new QuestionEvaluationContract(
            question.Id,
            submittedOption.Id,
            submittedOption.IsCorrect,
            question.ExplanationVi,
            patternCodes);
    }

    public async Task<QuestionTutorContextContract?> GetTutorContextAsync(
        Guid questionId,
        CancellationToken cancellationToken = default)
    {
        Question? question = await _dbContext.Questions
            .AsNoTracking()
            .FirstOrDefaultAsync(q => q.Id == questionId, cancellationToken)
            .ConfigureAwait(false);

        if (question is null)
        {
            return null;
        }

        return new QuestionTutorContextContract(
            question.Id,
            question.Content,
            question.ContentLevel.ToString(),
            question.ErrorPatternCodes.Select(static p => p.Value).ToList());
    }

    private static QuestionPromptContract ToPromptContract(Question question)
    {
        List<QuestionOptionContract> options = question.AnswerOptions
            .OrderBy(static o => o.DisplayOrder)
            .Select(static o => new QuestionOptionContract(o.Id, o.Text, o.DisplayOrder))
            .ToList();

        return new QuestionPromptContract(
            question.Id,
            question.Content,
            question.ContentLevel.ToString(),
            options,
            question.ContributedByName);
    }
}
