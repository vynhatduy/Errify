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

    public Task<IReadOnlyList<QuestionPromptContract>> GetRandomQuestionsAsync(
        int count,
        string? contentLevel = null,
        CancellationToken cancellationToken = default) =>
        GetRandomQuestionsAsync(count, contentLevel, excludeQuestionIds: null, cancellationToken);

    public async Task<IReadOnlyList<QuestionPromptContract>> GetRandomQuestionsAsync(
        int count,
        string? contentLevel,
        IReadOnlyCollection<Guid>? excludeQuestionIds,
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

        if (excludeQuestionIds is { Count: > 0 })
        {
            query = query.Where(q => !excludeQuestionIds.Contains(q.Id));
        }

        return await SelectRandomPromptsAsync(query, count, cancellationToken).ConfigureAwait(false);
    }

    public Task<IReadOnlyList<QuestionPromptContract>> GetRandomQuestionsByPatternAsync(
        string errorPatternCode,
        int count,
        IReadOnlyCollection<Guid>? excludeQuestionIds = null,
        CancellationToken cancellationToken = default) =>
        GetRandomQuestionsByPatternAsync(errorPatternCode, count, excludeQuestionIds, contentLevel: null, cancellationToken);

    public async Task<IReadOnlyList<QuestionPromptContract>> GetRandomQuestionsByPatternAsync(
        string errorPatternCode,
        int count,
        IReadOnlyCollection<Guid>? excludeQuestionIds,
        string? contentLevel,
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

        if (!string.IsNullOrWhiteSpace(contentLevel))
        {
            if (!Enum.TryParse<ContentLevel>(contentLevel.Trim(), ignoreCase: true, out ContentLevel parsedLevel) ||
                !Enum.IsDefined(parsedLevel))
            {
                return [];
            }

            query = query.Where(q => q.ContentLevel == parsedLevel);
        }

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

        // Over-fetch candidates so we can skip near-duplicate sentence templates and repeated target answers.
        int fetchCount = Math.Min(candidateIds.Count, Math.Max(count * 8, count + 40));
        List<Guid> selectedIds = candidateIds.Take(fetchCount).ToList();
        List<Question> selectedQuestions = await _dbContext.Questions
            .AsNoTracking()
            .Where(q => selectedIds.Contains(q.Id))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        Dictionary<Guid, Question> byId = selectedQuestions.ToDictionary(static q => q.Id);
        List<Question> orderedQuestions = [];
        foreach (Guid id in selectedIds)
        {
            if (byId.TryGetValue(id, out Question? question))
            {
                orderedQuestions.Add(question);
            }
        }

        return SelectDiversePrompts(orderedQuestions, count);
    }

    internal static IReadOnlyList<QuestionPromptContract> SelectDiversePrompts(
        IReadOnlyList<Question> orderedCandidates,
        int count)
    {
        var prompts = new List<QuestionPromptContract>(count);
        var sameAnswerDifferentTemplate = new List<Question>();
        var overflow = new List<Question>();
        var seenTemplates = new HashSet<string>(StringComparer.Ordinal);
        var seenCorrectAnswers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Question question in orderedCandidates)
        {
            string templateSig = BuildTemplateSignature(question.Content);
            string answerSig = BuildCorrectAnswerSignature(question);

            bool templateIsNew = !seenTemplates.Contains(templateSig);
            bool answerIsNew = string.IsNullOrEmpty(answerSig) || !seenCorrectAnswers.Contains(answerSig);

            if (templateIsNew && answerIsNew)
            {
                seenTemplates.Add(templateSig);
                if (!string.IsNullOrEmpty(answerSig))
                {
                    seenCorrectAnswers.Add(answerSig);
                }

                prompts.Add(ToPromptContract(question));
                if (prompts.Count == count)
                {
                    return prompts;
                }
            }
            else if (templateIsNew)
            {
                sameAnswerDifferentTemplate.Add(question);
            }
            else
            {
                overflow.Add(question);
            }
        }

        // Pass 2: allow repeated correct answer as long as the sentence template is distinct.
        foreach (Question question in sameAnswerDifferentTemplate)
        {
            string templateSig = BuildTemplateSignature(question.Content);
            if (seenTemplates.Add(templateSig))
            {
                prompts.Add(ToPromptContract(question));
                if (prompts.Count == count)
                {
                    return prompts;
                }
            }
            else
            {
                overflow.Add(question);
            }
        }

        // Pass 3: only if pool lacks enough distinct templates, fill remaining slots to preserve count.
        foreach (Question question in overflow)
        {
            prompts.Add(ToPromptContract(question));
            if (prompts.Count == count)
            {
                break;
            }
        }

        return prompts;
    }

    private static string BuildCorrectAnswerSignature(Question question)
    {
        string? correctText = question.AnswerOptions
            .FirstOrDefault(static o => o.IsCorrect)?.Text;

        if (string.IsNullOrWhiteSpace(correctText))
        {
            return string.Empty;
        }

        return string.Join(
            ' ',
            correctText.Trim().ToLowerInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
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
            string afterBlank = normalized[(blankIndex + 3)..].Trim().TrimEnd('.', '!', '?');
            if (afterBlank.Length >= 16)
            {
                return afterBlank;
            }

            string beforeBlank = normalized[..blankIndex].Trim();
            if (beforeBlank.Length > 0)
            {
                // Strip leading subject tokens (e.g. "Ms. Trang", "The new sales director")
                // so sentences generated from the same template with swapped subjects collide.
                string[] words = beforeBlank.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                string stem = words.Length >= 5
                    ? string.Join(' ', words.TakeLast(4))
                    : (words.Length >= 3 ? string.Join(' ', words.Skip(2)) : beforeBlank);

                return string.IsNullOrEmpty(afterBlank) ? stem : $"{stem}___{afterBlank}";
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
            .FirstOrDefaultAsync(
                q => q.Id == questionId && q.ApprovalStatus == QuestionApprovalStatus.Approved,
                cancellationToken)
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
            .AsSplitQuery()
            .FirstOrDefaultAsync(
                q => q.Id == questionId && q.ApprovalStatus == QuestionApprovalStatus.Approved,
                cancellationToken)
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

    public Task<IReadOnlyList<ReflexQuestionPromptContract>> GetReflexClusteredQuestionsAsync(
        IReadOnlyList<string>? preferredErrorPatternCodes,
        int clusterCount,
        int questionsPerCluster,
        string? contentLevel = null,
        CancellationToken cancellationToken = default)
        => GetReflexClusteredQuestionsAsync(
            preferredErrorPatternCodes,
            clusterCount,
            questionsPerCluster,
            contentLevel,
            totalQuestions: null,
            tenseGroup: null,
            cancellationToken);

    public async Task<IReadOnlyList<ReflexQuestionPromptContract>> GetReflexClusteredQuestionsAsync(
        IReadOnlyList<string>? preferredErrorPatternCodes,
        int clusterCount,
        int questionsPerCluster,
        string? contentLevel,
        int? totalQuestions,
        string? tenseGroup,
        CancellationToken cancellationToken = default)
    {
        if (clusterCount <= 0 || questionsPerCluster <= 0)
        {
            return [];
        }

        List<ReflexQuestion> reflexPool = await _dbContext.ReflexQuestions
            .AsNoTracking()
            .OrderBy(static r => r.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (reflexPool.Count > 0)
        {
            if (totalQuestions is null && string.IsNullOrWhiteSpace(tenseGroup))
            {
                return BuildBlockedThenMixedSequence(reflexPool);
            }

            return BuildConfiguredReflexSequence(reflexPool, totalQuestions ?? 16, tenseGroup);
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
        ReflexQuestion? reflex = await _dbContext.ReflexQuestions
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == questionId, cancellationToken)
            .ConfigureAwait(false);

        if (reflex is not null)
        {
            string normalizedSubmitted = NormalizeReflexText(submittedText);
            IReadOnlyList<string> acceptedAnswers = reflex.GetAcceptedAnswers();
            bool reflexCorrect = !string.IsNullOrEmpty(normalizedSubmitted) &&
                                 acceptedAnswers.Any(answer =>
                                     string.Equals(
                                         normalizedSubmitted,
                                         NormalizeReflexText(answer),
                                         StringComparison.OrdinalIgnoreCase));

            string ruleVi = reflex.RuleVi;
            if (reflexCorrect &&
                !string.Equals(normalizedSubmitted, NormalizeReflexText(reflex.CorrectAnswer), StringComparison.OrdinalIgnoreCase))
            {
                ruleVi = $"{reflex.RuleVi} (Chấp nhận cả thì quá khứ đơn '{normalizedSubmitted}' khi câu có 'before' thể hiện rõ thứ tự thời gian; dạng quá khứ hoàn thành chuẩn là '{reflex.CorrectAnswer}'.)";
            }

            return new ReflexQuestionEvaluationContract(
                reflex.Id,
                reflexCorrect,
                reflex.CorrectAnswer,
                ruleVi,
                [reflex.GetErrorPatternCode()]);
        }

        Question? question = await _dbContext.Questions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                q => q.Id == questionId && q.ApprovalStatus == QuestionApprovalStatus.Approved,
                cancellationToken)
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

    private IReadOnlyList<ReflexQuestionPromptContract> BuildBlockedThenMixedSequence(List<ReflexQuestion> pool)
    {
        var usedIds = new HashSet<Guid>();
        var result = new List<ReflexQuestionPromptContract>(16);

        // Group 1: Blocked PastSimple (4 questions sharing one past signal tag, verbs shuffled)
        List<ReflexQuestion> pastGroup = SelectBlockedCluster(pool, ReflexTenseGroup.PastSimple, 4, usedIds);
        result.AddRange(pastGroup.Select(ToReflexPrompt));

        // Group 2: Blocked PresentSimple (4 questions sharing one present signal tag, verbs shuffled)
        List<ReflexQuestion> presentGroup = SelectBlockedCluster(pool, ReflexTenseGroup.PresentSimple, 4, usedIds);
        result.AddRange(presentGroup.Select(ToReflexPrompt));

        // Group 3: Mixed (8 questions combining PastSimple + PresentSimple + irregulars)
        List<ReflexQuestion> remaining = pool
            .Where(r => !usedIds.Contains(r.Id))
            .ToList();

        Shuffle(remaining);

        List<ReflexQuestion> mixedIrregulars = remaining.Where(static r => r.IsIrregular).ToList();
        List<ReflexQuestion> mixedRegulars = remaining.Where(static r => !r.IsIrregular).ToList();

        var mixedPool = new List<ReflexQuestion>(8);
        foreach (ReflexQuestion item in mixedIrregulars.Take(4))
        {
            mixedPool.Add(item);
            usedIds.Add(item.Id);
        }

        foreach (ReflexQuestion item in mixedRegulars.Concat(mixedIrregulars.Skip(4)))
        {
            if (mixedPool.Count >= 8)
            {
                break;
            }

            if (usedIds.Add(item.Id))
            {
                mixedPool.Add(item);
            }
        }

        Shuffle(mixedPool);
        result.AddRange(mixedPool.Select(ToReflexPrompt));

        return result;
    }

    private IReadOnlyList<ReflexQuestionPromptContract> BuildConfiguredReflexSequence(
        List<ReflexQuestion> pool,
        int totalQuestions,
        string? tenseGroup)
    {
        int targetCount = Math.Clamp(totalQuestions, 1, 100);
        string? trimmedTense = tenseGroup?.Trim();

        if (!string.IsNullOrWhiteSpace(trimmedTense) &&
            !string.Equals(trimmedTense, "All", StringComparison.OrdinalIgnoreCase) &&
            Enum.TryParse<ReflexTenseGroup>(trimmedTense, ignoreCase: true, out ReflexTenseGroup parsedTense) &&
            Enum.IsDefined(parsedTense))
        {
            List<ReflexQuestion> tensePool = pool
                .Where(r => r.TenseGroup == parsedTense)
                .ToList();

            if (tensePool.Count == 0)
            {
                return [];
            }

            return SelectBalancedBySignalAndIrregularity(tensePool, targetCount)
                .Select(ToReflexPrompt)
                .ToList();
        }

        if (string.Equals(trimmedTense, "All", StringComparison.OrdinalIgnoreCase))
        {
            var byTense = pool
                .GroupBy(static r => r.TenseGroup)
                .Select(g =>
                {
                    List<ReflexQuestion> items = g.ToList();
                    Shuffle(items);
                    return items;
                })
                .ToList();

            Shuffle(byTense);

            var selectedAll = new List<ReflexQuestion>(targetCount);
            var used = new HashSet<Guid>();
            int round = 0;
            while (selectedAll.Count < targetCount)
            {
                bool addedInRound = false;
                foreach (List<ReflexQuestion> tenseItems in byTense)
                {
                    if (round < tenseItems.Count && used.Add(tenseItems[round].Id))
                    {
                        selectedAll.Add(tenseItems[round]);
                        addedInRound = true;
                        if (selectedAll.Count >= targetCount)
                        {
                            break;
                        }
                    }
                }

                if (!addedInRound)
                {
                    break;
                }

                round++;
            }

            Shuffle(selectedAll);
            return selectedAll.Select(ToReflexPrompt).ToList();
        }

        // Default mode (PastSimple + PresentSimple + Mixed) scaled to targetCount
        int blockedPastCount = Math.Max(1, targetCount / 4);
        int blockedPresentCount = Math.Max(1, targetCount / 4);
        if (blockedPastCount + blockedPresentCount >= targetCount)
        {
            blockedPastCount = Math.Max(1, targetCount / 3);
            blockedPresentCount = Math.Max(0, (targetCount - blockedPastCount) / 2);
        }

        var usedIds = new HashSet<Guid>();
        var result = new List<ReflexQuestionPromptContract>(targetCount);

        List<ReflexQuestion> pastGroup = SelectBlockedCluster(pool, ReflexTenseGroup.PastSimple, blockedPastCount, usedIds);
        result.AddRange(pastGroup.Select(ToReflexPrompt));

        if (blockedPresentCount > 0)
        {
            List<ReflexQuestion> presentGroup = SelectBlockedCluster(pool, ReflexTenseGroup.PresentSimple, blockedPresentCount, usedIds);
            result.AddRange(presentGroup.Select(ToReflexPrompt));
        }

        int mixedTarget = targetCount - result.Count;
        if (mixedTarget > 0)
        {
            List<ReflexQuestion> remaining = pool
                .Where(r => !usedIds.Contains(r.Id))
                .ToList();

            List<ReflexQuestion> mixed = SelectBalancedBySignalAndIrregularity(remaining, mixedTarget);
            result.AddRange(mixed.Select(ToReflexPrompt));
        }

        return result;
    }

    private List<ReflexQuestion> SelectBalancedBySignalAndIrregularity(List<ReflexQuestion> candidates, int targetCount)
    {
        if (candidates.Count <= targetCount)
        {
            var copy = candidates.ToList();
            Shuffle(copy);
            return copy;
        }

        var items = candidates.ToList();
        Shuffle(items);

        List<ReflexQuestion> irregulars = items.Where(static r => r.IsIrregular).ToList();
        List<ReflexQuestion> regulars = items.Where(static r => !r.IsIrregular).ToList();

        int targetIrregular = Math.Min(irregulars.Count, targetCount / 2);
        var selected = new List<ReflexQuestion>(targetCount);
        var used = new HashSet<Guid>();

        foreach (ReflexQuestion item in irregulars.Take(targetIrregular))
        {
            if (used.Add(item.Id))
            {
                selected.Add(item);
            }
        }

        foreach (ReflexQuestion item in regulars.Concat(irregulars.Skip(targetIrregular)))
        {
            if (selected.Count >= targetCount)
            {
                break;
            }

            if (used.Add(item.Id))
            {
                selected.Add(item);
            }
        }

        Shuffle(selected);
        return selected;
    }

    private List<ReflexQuestion> SelectBlockedCluster(
        List<ReflexQuestion> pool,
        ReflexTenseGroup tenseGroup,
        int targetCount,
        HashSet<Guid> usedIds)
    {
        var bySignal = pool
            .Where(r => r.TenseGroup == tenseGroup && !usedIds.Contains(r.Id))
            .GroupBy(static r => r.SignalTag, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(static g => g.Count())
            .FirstOrDefault();

        if (bySignal is null)
        {
            return [];
        }

        List<ReflexQuestion> clusterItems = bySignal.ToList();
        Shuffle(clusterItems);

        List<ReflexQuestion> selected = clusterItems.Take(targetCount).ToList();
        foreach (ReflexQuestion item in selected)
        {
            usedIds.Add(item.Id);
        }

        return selected;
    }

    private void Shuffle<T>(List<T> list)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static ReflexQuestionPromptContract ToReflexPrompt(ReflexQuestion r) => new(
        r.Id,
        r.FormatPromptSentence(),
        "A1",
        r.SignalTag,
        [],
        r.BaseVerb,
        r.TenseGroup.ToString(),
        r.IsIrregular);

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
