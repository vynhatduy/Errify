using Errify.QuestionBank.Contracts;
using FluentAssertions;

namespace Errify.Tests.Unit.QuestionBank;

[Trait("Category", "Unit")]
public sealed class OptionCasingNormalizerTests
{
    [Fact]
    public void NormalizeOptionText_WhenMidSentenceCopulaCapitalized_ShouldLowercase()
    {
        const string content = "The new customer support software ___ more efficient than the previous system.";

        OptionCasingNormalizer.NormalizeOptionText(content, "Is").Should().Be("is");
        OptionCasingNormalizer.NormalizeOptionText(content, "Are").Should().Be("are");
        OptionCasingNormalizer.NormalizeOptionText(content, "Was").Should().Be("was");
        OptionCasingNormalizer.NormalizeExplanation("Đáp án đúng là 'Is' vì chủ ngữ số ít.", "Is", "is")
            .Should().Be("Đáp án đúng là 'is' vì chủ ngữ số ít.");
    }

    [Fact]
    public void NormalizeOptionText_WhenAtSentenceStartOrPronounIOrProperNoun_ShouldPreserveCapitalization()
    {
        OptionCasingNormalizer.NormalizeOptionText("___ she coming to the meeting?", "Is").Should().Be("Is");
        OptionCasingNormalizer.NormalizeOptionText("Yesterday ___ went to school.", "I").Should().Be("I");
        OptionCasingNormalizer.NormalizeOptionText("Tomorrow ___ going to Da Nang.", "I'm").Should().Be("I'm");
        OptionCasingNormalizer.NormalizeOptionText("She speaks ___ fluently.", "English").Should().Be("English");
        OptionCasingNormalizer.NormalizeOptionText("He bought a new ___ yesterday.", "TV").Should().Be("TV");
    }
}
