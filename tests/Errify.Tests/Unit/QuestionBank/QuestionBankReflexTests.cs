using Errify.QuestionBank.Contracts;
using Errify.QuestionBank.Domain.Entities;
using Errify.QuestionBank.Domain.Enums;
using Errify.QuestionBank.Domain.ValueObjects;
using Errify.QuestionBank.Infrastructure.Seed;
using Errify.SharedKernel.Exceptions;
using FluentAssertions;

namespace Errify.Tests.Unit.QuestionBank;

[Trait("Category", "Unit")]
public sealed class QuestionBankReflexTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 12, 4, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Question_CreateWithSignalTag_ShouldNormalizeAndValidateLength()
    {
        Question question = Question.Create(
            Guid.NewGuid(),
            "I ___ (walk) <yesterday>.",
            ContentLevel.A1,
            "Dấu hiệu yesterday dùng thì quá khứ đơn.",
            QuestionSource.Manual,
            [
                AnswerOption.Create(Guid.NewGuid(), "walked", isCorrect: true, displayOrder: 0),
                AnswerOption.Create(Guid.NewGuid(), "walk", isCorrect: false, displayOrder: 1)
            ],
            [ErrorPatternCode.Create("PAST_TENSE_MISSING_ED")],
            FixedNow,
            signalTag: "  yesterday  ");

        question.SignalTag.Should().Be("yesterday");

        Action tooLong = () => question.SetSignalTag(new string('a', 101));
        tooLong.Should().Throw<DomainException>()
            .Which.ErrorCode.Should().Be("QuestionBank.InvalidSignalTag");
    }

    [Fact]
    public void ReflexQuestionPromptContract_ShouldNotExposeCorrectAnswerFields_Inv01()
    {
        var propNames = typeof(ReflexQuestionPromptContract)
            .GetProperties()
            .Select(static p => p.Name)
            .ToArray();

        propNames.Should().NotContain(static n =>
            n.Contains("Correct", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Answer", StringComparison.OrdinalIgnoreCase) ||
            n.Contains("Explanation", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ReflexSignalSeeder_ShouldProvideYesterdayAndEveryDayClusters()
    {
        IReadOnlyList<Question> clusters = ReflexSignalSeeder.BuildDefaultClusters(FixedNow);

        clusters.Should().HaveCountGreaterThanOrEqualTo(12);
        clusters.Where(static q => q.SignalTag == "yesterday").Should().HaveCountGreaterThanOrEqualTo(3);
        clusters.Where(static q => q.SignalTag == "every day").Should().HaveCountGreaterThanOrEqualTo(3);
    }
}
