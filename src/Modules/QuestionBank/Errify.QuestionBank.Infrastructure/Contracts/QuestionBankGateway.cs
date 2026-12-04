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

        // Over-fetch candidates so we can skip near-duplicate sentence templates while preserving requested count.
        int fetchCount = Math.Min(candidateIds.Count, Math.Max(count * 5, count + 24));
        List<Guid> selectedIds = candidateIds.Take(fetchCount).ToList();
        List<Question> selectedQuestions = await _dbContext.Questions
            .AsNoTracking()
            .Where(q => selectedIds.Contains(q.Id))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, Question> byId = selectedQuestions.ToDictionary(static q => q.Id);
        var prompts = new List<QuestionPromptContract>(count);
        var overflow = new List<QuestionPromptContract>();
        var seenSignatures = new HashSet<string>(StringComparer.Ordinal);

        foreach (Guid id in selectedIds)
        {
            if (!byId.TryGetValue(id, out Question? question))
            {
                continue;
            }

            QuestionPromptContract prompt = ToPromptContract(question);
            string signature = BuildTemplateSignature(question.Content);
            if (seenSignatures.Add(signature))
            {
                prompts.Add(prompt);
                if (prompts.Count == count)
                {
                    break;
                }
            }
            else
            {
                overflow.Add(prompt);
            }
        }

        if (prompts.Count < count && overflow.Count > 0)
        {
            foreach (QuestionPromptContract prompt in overflow)
            {
                prompts.Add(prompt);
                if (prompts.Count == count)
                {
                    break;
                }
            }
        }

        return prompts;
    }

    internal static string BuildTemplateSignature(string content)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            return string.Empty;
        }

        string normalized = string.Join(
            ' ',
            content.Trim().ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        int blankIndex = normalized.IndexOf("___", StringComparison.Ordinal);
        if (blankIndex >= 0)
        {
            string afterBlank = normalized[(blankIndex + 3)..].Trim();
            if (afterBlank.Length >= 20)
            {
                return afterBlank;
            }

            string beforeBlank = normalized[..blankIndex].Trim();
            if (beforeBlank.Length >= 20)
            {
                return beforeBlank;
            }
        }

        return normalized;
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

        Guid? correctOptionId = question.AnswerOptions
            .FirstOrDefault(static o => o.IsCorrect)?.Id;

        return new QuestionEvaluationContract(
            question.Id,
            submittedOption.Id,
            submittedOption.IsCorrect,
            question.ExplanationVi,
            patternCodes,
            correctOptionId);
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

    public async Task<IReadOnlyList<ReflexQuestionPromptContract>> GetReflexClusteredQuestionsAsync(
        IReadOnlyList<string>? preferredErrorPatternCodes,
        int clusterCount,
        int questionsPerCluster,
        string? contentLevel = null,
        CancellationToken cancellationToken = default)
    {
        if (clusterCount <= 0 || questionsPerCluster <= 0)
        {
            return [];
        }

        IQueryable<Question> query = _dbContext.Questions
            .AsNoTracking()
            .Where(static q => q.ApprovalStatus == QuestionApprovalStatus.Approved)
            .Where(static q => q.SignalTag != null && q.SignalTag != string.Empty);

        if (!string.IsNullOrWhiteSpace(contentLevel))
        {
            if (!Enum.TryParse<ContentLevel>(contentLevel.Trim(), ignoreCase: true, out ContentLevel parsedLevel) ||
                !Enum.IsDefined(parsedLevel))
            {
                return [];
            }

            query = query.Where(q => q.ContentLevel == parsedLevel);
        }

        List<Question> candidates = await query
            .OrderBy(static q => q.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (candidates.Count == 0)
        {
            return [];
        }

        var preferredSet = preferredErrorPatternCodes is { Count: > 0 }
            ? new HashSet<string>(preferredErrorPatternCodes, StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var clusters = candidates
            .GroupBy(static q => q.SignalTag!, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Any())
            .Select(g =>
            {
                List<Question> items = g.ToList();
                int matchCount = items.Count(q => q.ErrorPatternCodes.Any(p => preferredSet.Contains(p.Value)));
                return (SignalTag: g.Key, MatchCount: matchCount, Items: items);
            })
            .ToList();

        // Shuffle clusters first with IRandom (INV-10), then stably sort by weak pattern match count desc
        for (int i = clusters.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            (clusters[i], clusters[j]) = (clusters[j], clusters[i]);
        }

        List<(string SignalTag, int MatchCount, List<Question> Items)> orderedClusters = clusters
            .OrderByDescending(static c => c.MatchCount)
            .Take(clusterCount)
            .ToList();

        var result = new List<ReflexQuestionPromptContract>(orderedClusters.Count * questionsPerCluster);
        foreach ((string signalTag, int _, List<Question> items) in orderedClusters)
        {
            // Shuffle items within cluster, then prioritize weak-pattern questions first
            for (int i = items.Count - 1; i > 0; i--)
            {
                int j = _random.Next(i + 1);
                (items[i], items[j]) = (items[j], items[i]);
            }

            IEnumerable<Question> selected = items
                .OrderByDescending(q => q.ErrorPatternCodes.Any(p => preferredSet.Contains(p.Value)))
                .Take(questionsPerCluster);

            foreach (Question question in selected)
            {
                List<QuestionOptionContract> options = question.AnswerOptions
                    .OrderBy(static o => o.DisplayOrder)
                    .Select(static o => new QuestionOptionContract(o.Id, o.Text, o.DisplayOrder))
                    .ToList();

                result.Add(new ReflexQuestionPromptContract(
                    question.Id,
                    question.Content,
                    question.ContentLevel.ToString(),
                    signalTag,
                    options));
            }
        }

        return result;
    }

    public async Task<ReflexQuestionEvaluationContract?> EvaluateReflexAttemptAsync(
        Guid questionId,
        string? submittedText,
        Guid? submittedAnswerOptionId,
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

        AnswerOption? correctOption = question.AnswerOptions.FirstOrDefault(static o => o.IsCorrect);
        if (correctOption is null)
        {
            return null;
        }

        bool isCorrect;
        if (submittedAnswerOptionId is Guid optionId && optionId != Guid.Empty)
        {
            isCorrect = correctOption.Id == optionId;
        }
        else
        {
            string normalizedSubmitted = NormalizeReflexText(submittedText);
            string normalizedCorrect = NormalizeReflexText(correctOption.Text);
            isCorrect = !string.IsNullOrEmpty(normalizedSubmitted) &&
                        string.Equals(normalizedSubmitted, normalizedCorrect, StringComparison.OrdinalIgnoreCase);
        }

        List<string> patternCodes = question.ErrorPatternCodes
            .Select(static p => p.Value)
            .ToList();

        return new ReflexQuestionEvaluationContract(
            question.Id,
            isCorrect,
            correctOption.Text,
            question.ExplanationVi,
            patternCodes);
    }

    private static string NormalizeReflexText(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        return string.Join(' ', value.Trim().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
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
