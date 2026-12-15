using Errify.QuestionBank.Domain.Enums;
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

    public string FormatPromptSentence()
    {
        string prompt = SentenceTemplate
            .Replace("<", string.Empty, StringComparison.Ordinal)
            .Replace(">", string.Empty, StringComparison.Ordinal)
            .Replace("{0}", $"______ ({BaseVerb})", StringComparison.Ordinal)
            .Trim();

        if (prompt.Length > 0 && prompt[^1] is not ('.' or '?' or '!'))
        {
            prompt += ".";
        }

        return prompt;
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
