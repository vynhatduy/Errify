using Errify.QuestionBank.Application.Models;
using Errify.QuestionBank.Application.SampleSeed;
using Errify.QuestionBank.Contracts;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.ValueObjects;
using Errify.QuestionBank.Infrastructure.Contracts;
using FluentAssertions;

namespace Errify.Tests.Unit.QuestionBank;

[Trait("Category", "Unit")]
public sealed class QuestionBankDiversityTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 28, 2, 0, 0, TimeSpan.Zero);

    [Fact]
    public void BuildTemplateSignature_ShouldCollideWhenOnlySubjectDiffers()
    {
        string sig1 = QuestionBankGateway.BuildTemplateSignature(
            "Ms. Trang described the new onboarding guide as remarkably ___.");
        string sig2 = QuestionBankGateway.BuildTemplateSignature(
            "The new sales director described the new onboarding guide as remarkably ___.");

        sig1.Should().Be(sig2);

        string tail1 = QuestionBankGateway.BuildTemplateSignature(
            "Ms. Trang found the new onboarding guide remarkably ___ because several steps were unclear.");
        string tail2 = QuestionBankGateway.BuildTemplateSignature(
            "The new sales director found the onboarding guide remarkably ___ because several steps were unclear.");

        tail1.Should().Be(tail2);
    }

    [Fact]
    public void SelectDiversePrompts_ShouldPreferDistinctTemplatesAndCorrectAnswers()
    {
        Question qConfusing1 = CreateQuestion("Ms. Trang described the new onboarding guide as remarkably ___.", "confusing", "confused", "ED_ING_ADJECTIVE_CONFUSION");
        Question qConfusing2 = CreateQuestion("The new sales director described the new onboarding guide as remarkably ___.", "confusing", "confused", "ED_ING_ADJECTIVE_CONFUSION");
        Question qEncouraging = CreateQuestion("Ms. Trang shared some genuinely ___ news about the quarterly bonus.", "encouraging", "encouraged", "ED_ING_ADJECTIVE_CONFUSION");
        Question qFrustrated = CreateQuestion("Mr. Quang grew ___ after waiting two hours for the courier.", "frustrated", "frustrating", "ED_ING_ADJECTIVE_CONFUSION");

        IReadOnlyList<QuestionPromptContract> selected = QuestionBankGateway.SelectDiversePrompts(
            [qConfusing1, qConfusing2, qEncouraging, qFrustrated],
            count: 3);

        selected.Select(static p => p.QuestionId)
            .Should().BeEquivalentTo([qConfusing1.Id, qEncouraging.Id, qFrustrated.Id]);
    }

    [Fact]
    public void ReplaceYetDistractorInConcessiveClause_ShouldReplaceYetWithSoAndAppendNote()
    {
        Question question = CreateQuestion(
            "Even though the deadline was tight, ___ kept everyone calm.",
            "the team leader",
            "yet the team leader",
            "ALTHOUGH_BUT_DOUBLE_CONJUNCTION",
            "Đã dùng 'Even though' thì không thêm 'but' ở vế còn lại.");

        bool changed = question.ReplaceYetDistractorInConcessiveClause(FixedNow);

        changed.Should().BeTrue();
        question.AnswerOptions.Select(static o => o.Text).Should().NotContain(static t => t.StartsWith("yet", StringComparison.OrdinalIgnoreCase));
        question.AnswerOptions.Select(static o => o.Text).Should().Contain("so the team leader");
        question.ExplanationVi.Should().Contain("'yet'");

        // Idempotent second call
        question.ReplaceYetDistractorInConcessiveClause(FixedNow.AddMinutes(1)).Should().BeFalse();
    }

    [Fact]
    public void SampleQuestionSeedValidator_ShouldRejectYetDistractorAfterEvenThough()
    {
        var invalid = new SampleSeedQuestionItem(
            "SEED-V1-ALTHOUGH_BUT_DOUBLE_CONJUNCTION-B1-001",
            "Even though the deadline was tight, ___ kept everyone calm.",
            ContentLevel.B1,
            "Đã dùng 'Even though' thì không thêm 'but' ở vế còn lại.",
            [
                new AnswerOptionInput("the team leader", true),
                new AnswerOptionInput("but the team leader", false),
                new AnswerOptionInput("yet the team leader", false),
                new AnswerOptionInput("however the team leader", false)
            ],
            ["ALTHOUGH_BUT_DOUBLE_CONJUNCTION"],
            "DBLC-B1-01");

        SampleSeedValidationReport report = SampleQuestionSeedValidator.Validate([invalid], requireCompleteCatalog: false);

        report.IsValid.Should().BeFalse();
        report.Issues.Should().Contain(static i => i.RuleCode == "P-DBL_CONJ" && i.Message.Contains("yet"));
    }

    private static Question CreateQuestion(
        string content,
        string correct,
        string distractor1,
        string patternCode,
        string explanation = "Giải thích mẫu tiếng Việt cho câu hỏi.")
    {
        return Question.Create(
            Guid.NewGuid(),
            content,
            ContentLevel.B1,
            explanation,
            QuestionSource.Manual,
            [
                AnswerOption.Create(Guid.NewGuid(), correct, isCorrect: true, displayOrder: 0),
                AnswerOption.Create(Guid.NewGuid(), distractor1, isCorrect: false, displayOrder: 1),
                AnswerOption.Create(Guid.NewGuid(), "wrong option A", isCorrect: false, displayOrder: 2),
                AnswerOption.Create(Guid.NewGuid(), "wrong option B", isCorrect: false, displayOrder: 3)
            ],
            [ErrorPatternCode.Create(patternCode)],
            FixedNow);
    }
}
