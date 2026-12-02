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
}
