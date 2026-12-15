using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Infrastructure.Seed;
using Errify.SharedKernel.Exceptions;
using FluentAssertions;

namespace Errify.Tests.Unit.QuestionBank;

[Trait("Category", "Unit")]
public sealed class ReflexQuestionTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 4, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ReflexQuestion_Create_ShouldNormalizeAndValidateRequiredFields()
    {
        ReflexQuestion question = ReflexQuestion.Create(
            Guid.NewGuid(),
            "  I {0} <yesterday>  ",
            " walk ",
            " walked ",
            " yesterday ",
            ReflexTenseGroup.PastSimple,
            " yesterday → V-ed ",
            isIrregular: false,
            FixedNow,
            externalKey: " reflex-walk-yesterday ");

        question.SentenceTemplate.Should().Be("I {0} <yesterday>");
        question.BaseVerb.Should().Be("walk");
        question.CorrectAnswer.Should().Be("walked");
        question.SignalTag.Should().Be("yesterday");
        question.TenseGroup.Should().Be(ReflexTenseGroup.PastSimple);
        question.RuleVi.Should().Be("yesterday → V-ed");
        question.IsIrregular.Should().BeFalse();
        question.ExternalKey.Should().Be("reflex-walk-yesterday");

        Action missingPlaceholder = () => ReflexQuestion.Create(
            Guid.NewGuid(),
            "I walked yesterday",
            "walk",
            "walked",
            "yesterday",
            ReflexTenseGroup.PastSimple,
            "yesterday → V-ed",
            isIrregular: false,
            FixedNow);

        missingPlaceholder.Should().Throw<DomainException>()
            .Which.ErrorCode.Should().Be("QuestionBank.InvalidReflexTemplate");
    }

    [Fact]
    public void ReflexQuestion_GetErrorPatternCode_ShouldReturnSingleTenseCode()
    {
        ReflexQuestion regularPast = ReflexQuestion.Create(
            Guid.NewGuid(),
            "I {0} <yesterday>",
            "walk",
            "walked",
            "yesterday",
            ReflexTenseGroup.PastSimple,
            "yesterday → V-ed",
            isIrregular: false,
            FixedNow);

        ReflexQuestion irregularPast = ReflexQuestion.Create(
            Guid.NewGuid(),
            "He {0} to school <yesterday>",
            "go",
            "went",
            "yesterday",
            ReflexTenseGroup.PastSimple,
            "yesterday → go → went",
            isIrregular: true,
            FixedNow);

        ReflexQuestion present = ReflexQuestion.Create(
            Guid.NewGuid(),
            "She {0} <every day>",
            "cook",
            "cooks",
            "every day",
            ReflexTenseGroup.PresentSimple,
            "every day + She → V-s",
            isIrregular: false,
            FixedNow);

        regularPast.GetErrorPatternCode().Should().Be("PAST_TENSE_MISSING_ED");
        irregularPast.GetErrorPatternCode().Should().Be("IRREGULAR_PAST_FORM_ERROR");
        present.GetErrorPatternCode().Should().Be("THIRD_PERSON_S_MISSING");
    }

    [Fact]
    public void ReflexSignalSeeder_ShouldSeed16PlusReflexQuestionsWithContrastPairAndIrregulars()
    {
        IReadOnlyList<ReflexQuestion> questions = ReflexSignalSeeder.BuildDefaultReflexQuestions(FixedNow);

        questions.Should().HaveCountGreaterThanOrEqualTo(16);
        questions.Where(static q => q.TenseGroup == ReflexTenseGroup.PastSimple).Should().HaveCountGreaterThanOrEqualTo(8);
        questions.Where(static q => q.TenseGroup == ReflexTenseGroup.PresentSimple).Should().HaveCountGreaterThanOrEqualTo(8);

        // Contrast pair: She cooked <yesterday> vs She cooks <every day>
        questions.Should().Contain(static q =>
            q.SentenceTemplate.Contains("She", StringComparison.OrdinalIgnoreCase) &&
            q.BaseVerb == "cook" &&
            q.CorrectAnswer == "cooked" &&
            q.SignalTag == "yesterday");

        questions.Should().Contain(static q =>
            q.SentenceTemplate.Contains("She", StringComparison.OrdinalIgnoreCase) &&
            q.BaseVerb == "cook" &&
            q.CorrectAnswer == "cooks" &&
            q.SignalTag == "every day");

        // Irregular verbs: go/went, eat/ate, see/saw, take/took
        questions.Should().Contain(static q => q.IsIrregular && q.BaseVerb == "go" && q.CorrectAnswer == "went");
        questions.Should().Contain(static q => q.IsIrregular && q.BaseVerb == "eat" && q.CorrectAnswer == "ate");
        questions.Should().Contain(static q => q.IsIrregular && q.BaseVerb == "see" && q.CorrectAnswer == "saw");
        questions.Should().Contain(static q => q.IsIrregular && q.BaseVerb == "take" && q.CorrectAnswer == "took");

        // All seeded templates must be clean English without angle brackets and end with punctuation
        questions.Should().OnlyContain(static q =>
            !q.SentenceTemplate.Contains('<') &&
            !q.SentenceTemplate.Contains('>') &&
            q.SentenceTemplate.EndsWith('.'));

        // Frequency adverbs (always/usually) appear before the verb placeholder
        questions.Where(static q => q.SignalTag is "always" or "usually")
            .Should().OnlyContain(static q => q.SentenceTemplate.Contains($"{q.SignalTag} {{0}}", StringComparison.Ordinal));
    }

    [Fact]
    public void FormatPromptSentence_ShouldStripLegacyAngleBracketsAndEnsurePeriod()
    {
        ReflexQuestion legacy = ReflexQuestion.Create(
            Guid.NewGuid(),
            "The research team {0} the survey <last night>",
            "launch",
            "launched",
            "last night",
            ReflexTenseGroup.PastSimple,
            "last night → V-ed",
            isIrregular: false,
            FixedNow);

        legacy.FormatPromptSentence().Should().Be("The research team ______ (launch) the survey last night.");
    }

    [Fact]
    public void ReflexQuestion_Create_ShouldSupportAllTwelveTenses()
    {
        ReflexTenseGroup[] allTenses = Enum.GetValues<ReflexTenseGroup>();
        allTenses.Should().HaveCount(12);

        foreach (ReflexTenseGroup tense in allTenses)
        {
            ReflexQuestion question = ReflexQuestion.Create(
                Guid.NewGuid(),
                "Our team {0} the weekly report <signal>",
                "write",
                "writes",
                "signal",
                tense,
                $"{tense} rule",
                isIrregular: false,
                FixedNow);

            question.TenseGroup.Should().Be(tense);
            question.GetErrorPatternCode().Should().NotBeNullOrWhiteSpace();
        }
    }
}
