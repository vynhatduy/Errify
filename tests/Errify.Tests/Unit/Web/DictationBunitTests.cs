using Bunit;
using Bunit.TestDoubles;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using DictationPage = Errify.Web.Components.Pages.Dictation;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class DictationBunitTests
{
    [Fact]
    public void DictationPage_ShouldOnlyAllowTypingAt1xSpeedAndPreserveTextWhenSlowingDown()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.AddTestAuthorization().SetAuthorized("learner@errify.local");

        Guid packId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetDictationPacksAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<IReadOnlyList<DictationPackListItemViewModel>>.Success(
                [new DictationPackListItemViewModel(packId, "Pack 1", "Desc", "B1", true, 1, DateTimeOffset.UtcNow)],
                200));

        apiClient.GetDictationPackDetailAsync(packId, Arg.Any<CancellationToken>())
            .Returns(ApiResult<DictationPackDetailViewModel>.Success(
                new DictationPackDetailViewModel(
                    packId,
                    "Pack 1",
                    "Desc",
                    "B1",
                    true,
                    [new DictationItemSummaryViewModel(itemId, 1, "Clip 1", "01.mp3", null, 0)]),
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<DictationPage> cut = ctx.RenderComponent<DictationPage>();

        // Initially 1x -> textarea unlocked
        AngleSharp.Dom.IElement textarea = cut.Find("[data-testid='dictation-textarea']");
        textarea.HasAttribute("disabled").Should().BeFalse();

        // Enter some text at 1x
        textarea.Input("Hello world");

        // Switch to 0.5x -> textarea locked, text preserved, lock notice visible
        cut.Find("[data-testid='speed-btn-05']").Click();
        textarea = cut.Find("[data-testid='dictation-textarea']");
        textarea.HasAttribute("disabled").Should().BeTrue();
        cut.Find("[data-testid='speed-lock-notice']").TextContent.Should().Contain("0.5x");

        // Switch to 0.75x -> still locked
        cut.Find("[data-testid='speed-btn-075']").Click();
        textarea = cut.Find("[data-testid='dictation-textarea']");
        textarea.HasAttribute("disabled").Should().BeTrue();
        cut.Find("[data-testid='speed-lock-notice']").TextContent.Should().Contain("0.75x");

        // Switch back to 1x -> unlocked again and text still preserved
        cut.Find("[data-testid='speed-btn-1']").Click();
        textarea = cut.Find("[data-testid='dictation-textarea']");
        textarea.HasAttribute("disabled").Should().BeFalse();
        textarea.GetAttribute("value").Should().Be("Hello world");
    }

    [Fact]
    public void DictationPage_WhenSubmitted_ShouldRenderHighlightedWrongAndMissingTokens()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.AddTestAuthorization().SetAuthorized("learner@errify.local");

        Guid packId = Guid.NewGuid();
        Guid itemId = Guid.NewGuid();

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetDictationPacksAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<IReadOnlyList<DictationPackListItemViewModel>>.Success(
                [new DictationPackListItemViewModel(packId, "Pack 1", null, "B1", true, 1, DateTimeOffset.UtcNow)],
                200));

        apiClient.GetDictationPackDetailAsync(packId, Arg.Any<CancellationToken>())
            .Returns(ApiResult<DictationPackDetailViewModel>.Success(
                new DictationPackDetailViewModel(
                    packId,
                    "Pack 1",
                    null,
                    "B1",
                    true,
                    [new DictationItemSummaryViewModel(itemId, 1, "Clip 1", "01.mp3", null, 0)]),
                200));

        apiClient.SubmitDictationAttemptAsync(itemId, "She go school", Arg.Any<CancellationToken>())
            .Returns(ApiResult<DictationEvaluationResultViewModel>.Success(
                new DictationEvaluationResultViewModel(
                    itemId,
                    "She go school",
                    "She goes to school",
                    50,
                    2,
                    4,
                    false,
                    [
                        new DictationDiffTokenViewModel("She", DictationDiffKindViewModel.Correct),
                        new DictationDiffTokenViewModel("go", DictationDiffKindViewModel.Wrong, "goes"),
                        new DictationDiffTokenViewModel("to", DictationDiffKindViewModel.Missing, "to"),
                        new DictationDiffTokenViewModel("school", DictationDiffKindViewModel.Correct)
                    ],
                    [
                        new DictationDiffTokenViewModel("She", DictationDiffKindViewModel.Correct),
                        new DictationDiffTokenViewModel("goes", DictationDiffKindViewModel.Wrong),
                        new DictationDiffTokenViewModel("to", DictationDiffKindViewModel.Missing),
                        new DictationDiffTokenViewModel("school", DictationDiffKindViewModel.Correct)
                    ]),
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<DictationPage> cut = ctx.RenderComponent<DictationPage>();
        cut.Find("[data-testid='dictation-textarea']").Input("She go school");
        cut.Find("[data-testid='btn-submit-dictation']").Click();

        AngleSharp.Dom.IElement diffBox = cut.Find("[data-testid='submitted-diff-box']");
        diffBox.QuerySelectorAll(".diff-wrong").Should().ContainSingle(e => e.TextContent.Contains("go") && e.TextContent.Contains("goes"));
        diffBox.QuerySelectorAll(".diff-missing").Should().ContainSingle(e => e.TextContent.Contains("to"));
        diffBox.QuerySelectorAll(".diff-correct").Should().HaveCount(2);
    }

    [Fact]
    public void DictationPage_WhenAudioFails_ShouldShowRetryButtonAndRecoverWithoutLosingItem()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.AddTestAuthorization().SetAuthorized("learner@errify.local");

        Guid packId = Guid.NewGuid();
        Guid item1 = Guid.NewGuid();
        Guid item2 = Guid.NewGuid();

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetDictationPacksAsync(Arg.Any<CancellationToken>())
            .Returns(ApiResult<IReadOnlyList<DictationPackListItemViewModel>>.Success(
                [new DictationPackListItemViewModel(packId, "Pack B1", null, "B1", true, 2, DateTimeOffset.UtcNow)],
                200));

        apiClient.GetDictationPackDetailAsync(packId, Arg.Any<CancellationToken>())
            .Returns(ApiResult<DictationPackDetailViewModel>.Success(
                new DictationPackDetailViewModel(
                    packId,
                    "Pack B1",
                    null,
                    "B1",
                    true,
                    [
                        new DictationItemSummaryViewModel(item1, 1, "Clip 1", "01.mp3", null, 0),
                        new DictationItemSummaryViewModel(item2, 2, "Clip 2", "02.mp3", null, 0)
                    ]),
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<DictationPage> cut = ctx.RenderComponent<DictationPage>();

        // Move to item 2, then simulate audio error event
        cut.FindAll("button").First(b => b.TextContent.Contains("Tiếp")).Click();
        cut.Find("audio").TriggerEvent("onerror", EventArgs.Empty);

        // Retry button should appear and play/replay/textarea should be disabled
        AngleSharp.Dom.IElement retryBtn = cut.Find("[data-testid='btn-retry-audio']");
        cut.Find("[data-testid='btn-toggle-play']").HasAttribute("disabled").Should().BeTrue();
        cut.Find("[data-testid='dictation-textarea']").HasAttribute("disabled").Should().BeTrue();

        // Clicking retry calls reloadAndPlay and recovers on the same item (Đoạn 2 / 2)
        retryBtn.Click();
        ctx.JSInterop.Invocations.Should().Contain(i => i.Identifier == "errifyDictationAudio.reloadAndPlay");
        cut.Find("[data-testid='dictation-textarea']").HasAttribute("disabled").Should().BeFalse();
        cut.Markup.Should().Contain("Đoạn 2 / 2");
    }
}
