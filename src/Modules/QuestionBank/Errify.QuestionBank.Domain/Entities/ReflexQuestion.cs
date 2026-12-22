using System.Text.RegularExpressions;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.Services;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;

namespace Errify.QuestionBank.Domain.Entities;

public sealed class ReflexQuestion : AggregateRoot
{
    private ReflexQuestion()
    {
    }

    private ReflexQuestion(
        Guid id,
        string sentenceTemplate,
        string baseVerb,
        string correctAnswer,
        string signalTag,
        ReflexTenseGroup tenseGroup,
        string ruleVi,
        bool isIrregular,
        string? externalKey,
        DateTimeOffset now)
        : base(id)
    {
        SentenceTemplate = sentenceTemplate;
        BaseVerb = baseVerb;
        CorrectAnswer = correctAnswer;
        SignalTag = signalTag;
        TenseGroup = tenseGroup;
        RuleVi = ruleVi;
        IsIrregular = isIrregular;
        ExternalKey = externalKey;
        CreatedAtUtc = now;
        UpdatedAtUtc = now;
    }

    public string SentenceTemplate { get; private set; } = string.Empty;

    public string BaseVerb { get; private set; } = string.Empty;

    public string CorrectAnswer { get; private set; } = string.Empty;

    public string SignalTag { get; private set; } = string.Empty;

    public ReflexTenseGroup TenseGroup { get; private set; }

    public string RuleVi { get; private set; } = string.Empty;

    public bool IsIrregular { get; private set; }

    public string? ExternalKey { get; private set; }

    public DateTimeOffset CreatedAtUtc { get; private set; }

    public DateTimeOffset UpdatedAtUtc { get; private set; }

    public static ReflexQuestion Create(
        Guid id,
        string sentenceTemplate,
        string baseVerb,
        string correctAnswer,
        string signalTag,
        ReflexTenseGroup tenseGroup,
        string ruleVi,
        bool isIrregular,
        DateTimeOffset now,
        string? externalKey = null)
    {
        if (id == Guid.Empty)
        {
            throw new DomainException("QuestionBank.InvalidReflexId", "Reflex question Id cannot be empty.");
        }

        (string normalizedTemplate, string normalizedVerb, string normalizedAnswer, string normalizedSignal, string normalizedRule, string? normalizedKey) =
            ValidateAndNormalize(sentenceTemplate, baseVerb, correctAnswer, signalTag, tenseGroup, ruleVi, externalKey);

        return new ReflexQuestion(
            id,
            normalizedTemplate,
            normalizedVerb,
            normalizedAnswer,
            normalizedSignal,
            tenseGroup,
            normalizedRule,
            isIrregular,
            normalizedKey,
            now);
    }

    public void Update(
        string sentenceTemplate,
        string baseVerb,
        string correctAnswer,
        string signalTag,
        ReflexTenseGroup tenseGroup,
        string ruleVi,
        bool isIrregular,
        DateTimeOffset now,
        string? externalKey = null)
    {
        (string normalizedTemplate, string normalizedVerb, string normalizedAnswer, string normalizedSignal, string normalizedRule, string? normalizedKey) =
            ValidateAndNormalize(sentenceTemplate, baseVerb, correctAnswer, signalTag, tenseGroup, ruleVi, externalKey);

        SentenceTemplate = normalizedTemplate;
        BaseVerb = normalizedVerb;
        CorrectAnswer = normalizedAnswer;
        SignalTag = normalizedSignal;
        TenseGroup = tenseGroup;
        RuleVi = normalizedRule;
        IsIrregular = isIrregular;
        ExternalKey = normalizedKey;
        UpdatedAtUtc = now;
    }

    public string GetErrorPatternCode() => TenseGroup switch
    {
        ReflexTenseGroup.PastSimple => IsIrregular ? "IRREGULAR_PAST_FORM_ERROR" : "PAST_TENSE_MISSING_ED",
        ReflexTenseGroup.PresentSimple => "THIRD_PERSON_S_MISSING",
        ReflexTenseGroup.PresentPerfect or ReflexTenseGroup.PastPerfect => "PERFECT_VS_PAST_SIMPLE",
        _ => "TENSE_FORM_ERROR"
    };

    private static readonly string[] PreVerbFrequencyAdverbs = ["always", "usually", "often"];

    private static readonly string[] NearFutureSignals =
    [
        "this afternoon",
        "this evening",
        "tonight",
        "tomorrow",
        "next week",
        "next month",
        "next year"
    ];

    public IReadOnlyList<string> GetAcceptedAnswers()
    {
        var accepted = new List<string>(3) { CorrectAnswer };

        void AddIfMissing(string candidate)
        {
            if (!string.IsNullOrWhiteSpace(candidate) &&
                !accepted.Contains(candidate, StringComparer.OrdinalIgnoreCase))
            {
                accepted.Add(candidate);
            }
        }

        if (TenseGroup == ReflexTenseGroup.PastPerfect &&
            (SignalTag.Contains("before ", StringComparison.OrdinalIgnoreCase) ||
             SentenceTemplate.Contains("before ", StringComparison.OrdinalIgnoreCase)))
        {
            AddIfMissing(ReflexVerbConjugator.ToPastSimple(BaseVerb));
        }

        if (TenseGroup == ReflexTenseGroup.PresentContinuous && !string.IsNullOrWhiteSpace(BaseVerb))
        {
            bool isNearFuture = NearFutureSignals.Any(s =>
                SignalTag.Contains(s, StringComparison.OrdinalIgnoreCase) ||
                SentenceTemplate.Contains(s, StringComparison.OrdinalIgnoreCase));
            bool isToday =
                string.Equals(SignalTag.Trim(), "today", StringComparison.OrdinalIgnoreCase) ||
                Regex.IsMatch(SentenceTemplate, @"\btoday\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

            if (isNearFuture || isToday)
            {
                AddIfMissing($"will {BaseVerb.Trim()}");
            }

            if (isToday)
            {
                AddIfMissing(ReflexVerbConjugator.ToPastSimple(BaseVerb));
            }
        }

        if (TenseGroup == ReflexTenseGroup.FuturePerfect &&
            !string.IsNullOrWhiteSpace(BaseVerb) &&
            (SignalTag.TrimStart().StartsWith("by ", StringComparison.OrdinalIgnoreCase) ||
             Regex.IsMatch(SentenceTemplate, @"\bby\s+(friday|monday|tuesday|wednesday|thursday|saturday|sunday|tomorrow|tonight|next\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) &&
            !SignalTag.Contains("already", StringComparison.OrdinalIgnoreCase) &&
            !SignalTag.Contains("for ", StringComparison.OrdinalIgnoreCase))
        {
            AddIfMissing($"will {BaseVerb.Trim()}");
        }

        return accepted;
    }

    public bool NormalizeLegacyTemplate(DateTimeOffset now)
    {
        string updatedTemplate = SentenceTemplate;
        string updatedSignal = SignalTag;
        bool changed = false;

        if (TenseGroup == ReflexTenseGroup.PresentSimple)
        {
            string moved = MoveTrailingFrequencyAdverbBeforePlaceholder(updatedTemplate);
            if (!string.Equals(moved, updatedTemplate, StringComparison.Ordinal))
            {
                updatedTemplate = moved;
                changed = true;
            }
        }

        if (TenseGroup == ReflexTenseGroup.PastPerfect)
        {
            if (updatedTemplate.Contains("before the deadline yesterday", StringComparison.OrdinalIgnoreCase))
            {
                updatedTemplate = Regex.Replace(
                    updatedTemplate,
                    "before the deadline yesterday",
                    "before the deadline passed",
                    RegexOptions.IgnoreCase);
                updatedSignal = "before the deadline passed";
                changed = true;
            }
            else if (updatedTemplate.Contains("before dinner yesterday", StringComparison.OrdinalIgnoreCase))
            {
                updatedTemplate = Regex.Replace(
                    updatedTemplate,
                    "before dinner yesterday",
                    "before we had dinner yesterday",
                    RegexOptions.IgnoreCase);
                updatedSignal = "before we had dinner yesterday";
                changed = true;
            }
        }

        string deduped = CollapseTrailingDoublePeriod(updatedTemplate);
        if (!string.Equals(deduped, updatedTemplate, StringComparison.Ordinal))
        {
            updatedTemplate = deduped;
            changed = true;
        }

        if (!changed)
        {
            return false;
        }

        SentenceTemplate = updatedTemplate;
        SignalTag = updatedSignal;
        UpdatedAtUtc = now;
        return true;
    }

    public string FormatPromptSentence()
    {
        string template = SentenceTemplate;
        if (TenseGroup == ReflexTenseGroup.PresentSimple)
        {
            template = MoveTrailingFrequencyAdverbBeforePlaceholder(template);
        }

        string prompt = template
            .Replace("<", string.Empty, StringComparison.Ordinal)
            .Replace(">", string.Empty, StringComparison.Ordinal)
            .Replace("{0}", $"______ ({BaseVerb})", StringComparison.Ordinal)
            .Trim();

        prompt = CollapseTrailingDoublePeriod(prompt);

        if (prompt.Length > 0 && prompt[^1] is not ('.' or '?' or '!'))
        {
            prompt += ".";
        }

        return prompt;
    }

    private static string MoveTrailingFrequencyAdverbBeforePlaceholder(string template)
    {
        string trimmed = template.Trim();
        int placeholderIdx = trimmed.IndexOf("{0}", StringComparison.Ordinal);
        if (placeholderIdx < 0)
        {
            return template;
        }

        foreach (string adverb in PreVerbFrequencyAdverbs)
        {
            Match match = Regex.Match(
                trimmed,
                $@"\s+{adverb}([\.\?!])?$",
                RegexOptions.IgnoreCase);
            if (!match.Success)
            {
                continue;
            }

            string trailingPunct = match.Groups[1].Success ? match.Groups[1].Value : string.Empty;
            string withoutAdverb = trimmed[..match.Index].TrimEnd() + trailingPunct;
            int idx = withoutAdverb.IndexOf("{0}", StringComparison.Ordinal);
            if (idx < 0)
            {
                return template;
            }

            string prefix = withoutAdverb[..idx].TrimEnd();
            string suffix = withoutAdverb[idx..];
            return string.IsNullOrEmpty(prefix)
                ? $"{adverb} {suffix}"
                : $"{prefix} {adverb} {suffix}";
        }

        return template;
    }

    private static string CollapseTrailingDoublePeriod(string text)
    {
        string result = text.Trim();
        while (result.EndsWith("..", StringComparison.Ordinal))
        {
            result = result[..^1];
        }

        return result;
    }

    private static (string Template, string Verb, string Answer, string Signal, string Rule, string? ExternalKey) ValidateAndNormalize(
        string sentenceTemplate,
        string baseVerb,
        string correctAnswer,
        string signalTag,
        ReflexTenseGroup tenseGroup,
        string ruleVi,
        string? externalKey)
    {
        if (!Enum.IsDefined(tenseGroup))
        {
            throw new DomainException("QuestionBank.InvalidReflexTenseGroup", "Reflex tense group is invalid.");
        }

        string normalizedTemplate = (sentenceTemplate ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalizedTemplate) ||
            normalizedTemplate.Length > 500 ||
            !normalizedTemplate.Contains("{0}", StringComparison.Ordinal))
        {
            throw new DomainException(
                "QuestionBank.InvalidReflexTemplate",
                "SentenceTemplate must be 1..500 characters and contain '{0}' placeholder.");
        }

        string normalizedVerb = (baseVerb ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalizedVerb) || normalizedVerb.Length > 100)
        {
            throw new DomainException("QuestionBank.InvalidReflexVerb", "BaseVerb must be 1..100 characters.");
        }

        string normalizedAnswer = (correctAnswer ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalizedAnswer) || normalizedAnswer.Length > 200)
        {
            throw new DomainException("QuestionBank.InvalidReflexAnswer", "CorrectAnswer must be 1..200 characters.");
        }

        string normalizedSignal = (signalTag ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalizedSignal) || normalizedSignal.Length > 100)
        {
            throw new DomainException("QuestionBank.InvalidSignalTag", "SignalTag must be 1..100 characters.");
        }

        string normalizedRule = (ruleVi ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(normalizedRule) || normalizedRule.Length > 1000)
        {
            throw new DomainException("QuestionBank.InvalidReflexRule", "RuleVi must be 1..1000 characters.");
        }

        string? normalizedKey = string.IsNullOrWhiteSpace(externalKey) ? null : externalKey.Trim();
        if (normalizedKey is { Length: > 256 })
        {
            throw new DomainException("QuestionBank.InvalidExternalKey", "ExternalKey cannot exceed 256 characters.");
        }

        return (normalizedTemplate, normalizedVerb, normalizedAnswer, normalizedSignal, normalizedRule, normalizedKey);
    }
}
