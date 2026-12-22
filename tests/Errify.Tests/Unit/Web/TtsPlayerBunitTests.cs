using Bunit;
using Errify.Web.Components.Shared;
using FluentAssertions;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
[Trait("Invariant", "INV-01")]
public sealed class TtsPlayerBunitTests
{
    [Fact]
    public void TtsPlayer_WhenClicked_ShouldBuildProperlyUrlEncodedTtsUrlAndEnterLoadingState()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        IRenderedComponent<TtsPlayer> cut = ctx.RenderComponent<TtsPlayer>(parameters => parameters
            .Add(p => p.Text, "She walks to school & reads!")
            .Add(p => p.Voice, "alloy")
            .Add(p => p.AriaLabel, "Nghe phát âm câu hỏi"));

        AngleSharp.Dom.IElement button = cut.Find("button");
        button.GetAttribute("aria-label").Should().Be("Nghe phát âm câu hỏi");

        button.Click();

        AngleSharp.Dom.IElement audio = cut.Find("audio");
        audio.GetAttribute("data-tts-src").Should().Be("/bff/audio/tts?text=She%20walks%20to%20school%20%26%20reads%21&voice=alloy");
        audio.HasAttribute("src").Should().BeFalse();

        cut.Find("button").GetAttribute("aria-busy").Should().Be("true");
        ctx.JSInterop.Invocations.Should().Contain(inv =>
            inv.Identifier == "errifyAudio.play" &&
            inv.Arguments.Count >= 2 &&
            string.Equals(inv.Arguments[1] as string, "/bff/audio/tts?text=She%20walks%20to%20school%20%26%20reads%21&voice=alloy", StringComparison.Ordinal));
    }

    [Fact]
    public void TtsPlayer_WhenAudioFiresOnPlayAndOnEnded_ShouldTransitionStatesCorrectly()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        IRenderedComponent<TtsPlayer> cut = ctx.RenderComponent<TtsPlayer>(parameters => parameters
            .Add(p => p.Text, "Practice makes progress.")
            .Add(p => p.Voice, "nova"));

        cut.Find("button").Click();

        cut.Find("audio").TriggerEvent("onplay", EventArgs.Empty);
        AngleSharp.Dom.IElement playingBtn = cut.Find("button");
        playingBtn.GetAttribute("aria-pressed").Should().Be("true");
        playingBtn.ClassList.Should().Contain("tts-playing");

        cut.Find("audio").TriggerEvent("onended", EventArgs.Empty);
        AngleSharp.Dom.IElement idleBtn = cut.Find("button");
        idleBtn.GetAttribute("aria-pressed").Should().Be("false");
        idleBtn.ClassList.Should().NotContain("tts-playing");
    }

    [Fact]
    public void TtsPlayer_WhenAudioFiresOnError_ShouldDisplayErrorAlert()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        IRenderedComponent<TtsPlayer> cut = ctx.RenderComponent<TtsPlayer>(parameters => parameters
            .Add(p => p.Text, "Audio failure test")
            .Add(p => p.Voice, "alloy"));

        cut.Find("button").Click();
        cut.Find("audio").TriggerEvent("onerror", EventArgs.Empty);

        cut.Find("button").ClassList.Should().Contain("tts-error");
        cut.Find("[role=\"alert\"]").TextContent.Should().Contain("Không thể phát âm thanh");
    }

    [Fact]
    public void TtsPlayer_WhenBlankSpeechReplacementProvided_ShouldPreserveBlankMarkerInTtsUrl()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        IRenderedComponent<TtsPlayer> cut = ctx.RenderComponent<TtsPlayer>(parameters => parameters
            .Add(p => p.Text, "The regional coordinator should ___ the contract carefully.")
            .Add(p => p.BlankSpeechReplacement, "blank")
            .Add(p => p.Voice, "alloy"));

        cut.Find("button").Click();

        string? src = cut.Find("audio").GetAttribute("data-tts-src");
        src.Should().Contain("should%2C%20blank%2C%20the%20contract");
    }

    [Fact]
    public void WebGuardrail_TtsPlayer_MustPreventLeaksAndSupportKeyboardA11y()
    {
        string webRoot = Path.Combine(FindSolutionRoot(), "src", "Host", "Errify.Web");
        string razorPath = Path.Combine(webRoot, "Components", "Shared", "TtsPlayer.razor");
        string jsPath = Path.Combine(webRoot, "wwwroot", "js", "tutorAudio.js");

        File.Exists(razorPath).Should().BeTrue();
        File.Exists(jsPath).Should().BeTrue();

        string razor = File.ReadAllText(razorPath);
        razor.Should().Contain("@implements IAsyncDisposable");
        razor.Should().Contain("@onkeydown:stopPropagation");
        razor.Should().Contain("aria-label");
        razor.Should().NotContain("localStorage");
        razor.Should().NotContain("sessionStorage");

        string js = File.ReadAllText(jsPath);
        js.Should().NotContain("localStorage");
        js.Should().NotContain("sessionStorage");
    }

    private static string FindSolutionRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Errify.sln")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("Could not locate Errify.sln.");
    }
}
