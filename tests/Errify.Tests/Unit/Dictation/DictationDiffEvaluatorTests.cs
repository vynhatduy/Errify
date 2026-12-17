using Errify.Dictation.Application.Models;
using Errify.Dictation.Application.Services;
using FluentAssertions;

namespace Errify.Tests.Unit.Dictation;

[Trait("Category", "Unit")]
public sealed class DictationDiffEvaluatorTests
{
    [Fact]
    public void Evaluate_WhenExactMatchIgnoringPunctuationAndCase_ShouldReturn100Percent()
    {
        Guid itemId = Guid.NewGuid();

        DictationEvaluationResultDto result = DictationDiffEvaluator.Evaluate(
            itemId,
            "I would like to reserve a table for two.",
            "i would like to reserve a table for two");

        result.ItemId.Should().Be(itemId);
        result.IsExactMatch.Should().BeTrue();
        result.AccuracyPercent.Should().Be(100);
        result.MatchedWords.Should().Be(9);
        result.TotalExpectedWords.Should().Be(9);
        result.SubmittedTokens.Should().OnlyContain(t => t.Kind == DictationDiffKind.Correct);
    }

    [Fact]
    public void Evaluate_WhenContainsWrongMissingAndExtraWords_ShouldHighlightEachPartAccurately()
    {
        Guid itemId = Guid.NewGuid();

        DictationEvaluationResultDto result = DictationDiffEvaluator.Evaluate(
            itemId,
            "She goes to school every morning",
            "She go to the school morning");

        result.IsExactMatch.Should().BeFalse();
        result.AccuracyPercent.Should().BeLessThan(100);

        result.SubmittedTokens.Should().Contain(t =>
            t.Text == "go" && t.Kind == DictationDiffKind.Wrong && t.ExpectedText == "goes");

        result.SubmittedTokens.Should().Contain(t =>
            t.Text == "the" && t.Kind == DictationDiffKind.Extra);

        result.SubmittedTokens.Should().Contain(t =>
            t.Kind == DictationDiffKind.Missing && t.ExpectedText == "every");

        result.SubmittedTokens.Should().Contain(t =>
            t.Text == "She" && t.Kind == DictationDiffKind.Correct);
    }

    [Theory]
    [InlineData(
        "Our study group will rehearse the final presentation in room two hundred four tomorrow.",
        "Our study group will rehearse the final presentation in room 204 tomorrow.")]
    [InlineData(
        "Our study group will rehearse the final presentation in room two hundred and four tomorrow.",
        "Our study group will rehearse the final presentation in room 204 tomorrow.")]
    [InlineData(
        "The train arrives at platform two oh four.",
        "The train arrives at platform 204.")]
    [InlineData(
        "She finished in twenty-first place with one thousand two hundred points.",
        "She finished in 21st place with 1,200 points.")]
    [InlineData(
        "The temperature rose to three point five degrees in nineteen ninety-eight.",
        "The temperature rose to 3.5 degrees in 1998.")]
    public void Evaluate_WhenEquivalentDigitsAndSpokenNumbersUsed_ShouldReturn100Percent(
        string expected,
        string submitted)
    {
        DictationEvaluationResultDto result = DictationDiffEvaluator.Evaluate(
            Guid.NewGuid(),
            expected,
            submitted);

        result.IsExactMatch.Should().BeTrue();
        result.AccuracyPercent.Should().Be(100);
        result.SubmittedTokens.Should().OnlyContain(t => t.Kind == DictationDiffKind.Correct);
    }

    [Fact]
    public void Evaluate_WhenWrongNumberWritten_ShouldMarkNumberAsWrong()
    {
        DictationEvaluationResultDto result = DictationDiffEvaluator.Evaluate(
            Guid.NewGuid(),
            "Meet in room two hundred four tomorrow.",
            "Meet in room 205 tomorrow.");

        result.IsExactMatch.Should().BeFalse();
        result.AccuracyPercent.Should().BeLessThan(100);
        result.SubmittedTokens.Should().Contain(t =>
            t.Text == "205" && t.Kind == DictationDiffKind.Wrong && t.ExpectedText == "two hundred four");
    }
}
