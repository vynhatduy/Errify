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

    [Fact]
    public void ReflexQuestion_FormatAndNormalizeLegacy_ShouldPlaceAlwaysBeforeVerbAndCollapseDoublePeriod()
    {
        ReflexQuestion legacy1 = ReflexQuestion.Create(
            Guid.NewGuid(),
            "Lan {0} the kitchen sink always.",
            "repair",
            "repairs",
            "always",
            ReflexTenseGroup.PresentSimple,
            "always + Lan → V-s",
            isIrregular: false,
            FixedNow);

        legacy1.FormatPromptSentence().Should().Be("Lan always ______ (repair) the kitchen sink.");
        legacy1.NormalizeLegacyTemplate(FixedNow.AddMinutes(1)).Should().BeTrue();
        legacy1.SentenceTemplate.Should().Be("Lan always {0} the kitchen sink.");

        ReflexQuestion doubleDot = ReflexQuestion.Create(
            Guid.NewGuid(),
            "She {0} the kitchen sink since 9 a.m..",
            "repair",
            "has been repairing",
            "since 9 a.m.",
            ReflexTenseGroup.PresentPerfectContinuous,
            "since 9 a.m.",
            isIrregular: false,
            FixedNow);

        doubleDot.FormatPromptSentence().Should().Be("She ______ (repair) the kitchen sink since 9 a.m.");
        doubleDot.NormalizeLegacyTemplate(FixedNow.AddMinutes(1)).Should().BeTrue();
        doubleDot.SentenceTemplate.Should().Be("She {0} the kitchen sink since 9 a.m.");
    }

    [Fact]
    public void ReflexQuestion_PastPerfectWithBefore_ShouldAcceptPastSimpleAndPastPerfect()
    {
        ReflexQuestion question = ReflexQuestion.Create(
            Guid.NewGuid(),
            "Minh {0} the report before the deadline yesterday.",
            "read",
            "had read",
            "before the deadline yesterday",
            ReflexTenseGroup.PastPerfect,
            "before + mốc quá khứ → had + V3",
            isIrregular: true,
            FixedNow);

        IReadOnlyList<string> accepted = question.GetAcceptedAnswers();
        accepted.Should().Contain("had read");
        accepted.Should().Contain("read");

        question.NormalizeLegacyTemplate(FixedNow.AddMinutes(1)).Should().BeTrue();
        question.SentenceTemplate.Should().Be("Minh {0} the report before the deadline passed.");
        question.SignalTag.Should().Be("before the deadline passed");
    }

    [Fact]
    public void ReflexQuestion_AmbiguousTimeSignals_ShouldAcceptGrammaticallyValidAlternatives()
    {
        ReflexQuestion thisAfternoon = ReflexQuestion.Create(
            Guid.NewGuid(),
            "The teacher {0} the parents this afternoon.",
            "meet",
            "is meeting",
            "this afternoon",
            ReflexTenseGroup.PresentContinuous,
            "this afternoon → hiện tại tiếp diễn",
            isIrregular: true,
            FixedNow);

        thisAfternoon.GetAcceptedAnswers().Should().Contain(["is meeting", "will meet"]);

        ReflexQuestion byFriday = ReflexQuestion.Create(
            Guid.NewGuid(),
            "By Friday, the manager {0} a decision.",
            "make",
            "will have made",
            "by Friday",
            ReflexTenseGroup.FuturePerfect,
            "by Friday → will have + V3",
            isIrregular: true,
            FixedNow);

        byFriday.GetAcceptedAnswers().Should().Contain(["will have made", "will make"]);

        ReflexQuestion today = ReflexQuestion.Create(
            Guid.NewGuid(),
            "I {0} the campaign today.",
            "launch",
            "am launching",
            "today",
            ReflexTenseGroup.PresentContinuous,
            "today → hiện tại tiếp diễn",
            isIrregular: false,
            FixedNow);

        today.GetAcceptedAnswers().Should().Contain(["am launching", "will launch", "launched"]);
    }
}
