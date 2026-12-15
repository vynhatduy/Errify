using Bunit;
using Errify.Web.Components.Admin;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using FluentAssertions;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
public sealed class AdminConsoleBunitTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task AdminQuestionsSection_ShouldRenderTable_OpenDrawerOnRowClick_AndConfirmDeleteFromActionColumn()
    {
        using var ctx = new TestContext();

        Guid qId = Guid.NewGuid();
        var sample = new AdminQuestionViewModel(
            qId,
            "She ___ to work every morning.",
            2,
            "Chia động từ ngôi thứ 3 số ít.",
            1,
            [
                new AdminAnswerOptionViewModel(Guid.NewGuid(), "walks", true, 0),
                new AdminAnswerOptionViewModel(Guid.NewGuid(), "walk", false, 1)
            ],
            ["THIRD_PERSON_S_MISSING"],
            "ext-q-1",
            FixedNow,
            FixedNow);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.SearchAdminQuestionsAsync(
                Arg.Any<string?>(),
                Arg.Any<int?>(),
                Arg.Any<int?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<int?>(),
                Arg.Any<CancellationToken>())
            .Returns(ApiResult<AdminQuestionsPageViewModel>.Success(
                new AdminQuestionsPageViewModel([sample], 1, 1),
                200));

        apiClient.DeleteAdminQuestionAsync(qId, Arg.Any<CancellationToken>())
            .Returns(ApiResult.Success(204));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<AdminQuestionsSection> cut = ctx.RenderComponent<AdminQuestionsSection>();

        cut.Find("table.admin-data-table").TextContent.Should().Contain("She ___ to work every morning.");
        cut.Find("th.col-action-head").TextContent.Trim().Should().Be("Action");

        // Click row -> opens edit drawer
        await cut.Find("tbody tr.clickable-row").ClickAsync(new MouseEventArgs());
        cut.Find("#question-drawer-title").TextContent.Should().Contain("Chi tiết câu hỏi");

        // Close drawer
        await cut.Find(".drawer-close-btn").ClickAsync(new MouseEventArgs());
        cut.FindAll("#question-drawer-title").Should().BeEmpty();

        // Click Delete in Action column -> opens confirm modal without opening drawer
        await cut.Find("td.col-action button.action-btn-danger").ClickAsync(new MouseEventArgs());
        cut.Find("#confirm-delete-title").TextContent.Should().Contain("Xác nhận xóa câu hỏi");

        // Confirm delete -> calls API
        await cut.Find(".admin-modal-footer button.errify-btn-danger").ClickAsync(new MouseEventArgs());
        await apiClient.Received(1).DeleteAdminQuestionAsync(qId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AdminUsersSection_ShouldRenderTable_ProtectSelfActions_AndOpenUserDrawerOnRowClick()
    {
        using var ctx = new TestContext();

        Guid selfId = Guid.NewGuid();
        Guid learnerId = Guid.NewGuid();

        var selfAdmin = new AdminUserViewModel(selfId, "admin@errify.vn", "Admin", true, 0, false, null, FixedNow);
        var learner = new AdminUserViewModel(learnerId, "learner@errify.vn", "Learner", false, 0, false, null, FixedNow);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.SearchAdminUsersAsync(
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<bool?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<int>(),
                Arg.Any<int>(),
                Arg.Any<CancellationToken>())
            .Returns(ApiResult<AdminUsersPageViewModel>.Success(
                new AdminUsersPageViewModel([selfAdmin, learner], 2, 1, 1, 0, 2),
                200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<AdminUsersSection> cut = ctx.RenderComponent<AdminUsersSection>(
            parameters => parameters.Add(p => p.CurrentUserId, selfId));

        var rows = cut.FindAll("tbody tr.clickable-row");
        rows.Should().HaveCount(2);

        // Self row action buttons must be disabled
        var selfDeleteBtn = rows[0].QuerySelector("button.action-btn-danger");
        selfDeleteBtn.Should().NotBeNull();
        selfDeleteBtn!.HasAttribute("disabled").Should().BeTrue();

        // Click learner row -> opens UserEditorDrawer
        await rows[1].ClickAsync(new MouseEventArgs());
        cut.Find("#user-drawer-title").TextContent.Should().Contain("learner@errify.vn");
    }

    [Fact]
    public async Task AdminAiSettingsSection_WhenTestingTts_ShouldCallApiAndRenderAudioPlayerAndDiagnostics()
    {
        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        var settings = new AdminAiSettingsViewModel(
            UseRealAi: false,
            Provider: "OpenAI",
            BaseUrl: "https://api.openai.com/v1/",
            HasApiKey: false,
            MaskedApiKey: null,
            ChatModel: "gpt-4o-mini",
            TtsModel: "tts-1",
            SttModel: "whisper-1",
            DefaultVoice: "nova",
            Source: "Default",
            UpdatedAtUtc: FixedNow);

        string sampleBase64 = Convert.ToBase64String([0x52, 0x49, 0x46, 0x46, 0x24, 0x00, 0x00, 0x00, 0x57, 0x41, 0x56, 0x45]);
        var ttsResult = new AiTtsTestResultViewModel(
            IsSuccess: true,
            Mode: "Fake AI",
            Provider: "FakeAiAudioGenerator",
            Model: "fake-wav-v2",
            Voice: "nova",
            LatencyMs: 12,
            ContentType: "audio/wav",
            AudioBytesLength: 15916,
            AudioBase64: sampleBase64,
            ErrorMessage: null);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.TestAdminAiTtsAsync(
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<bool?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(ApiResult<AiTtsTestResultViewModel>.Success(ttsResult, 200));

        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<AdminAiSettingsSection> cut = ctx.RenderComponent<AdminAiSettingsSection>(parameters =>
            parameters.Add(p => p.Settings, settings));

        await cut.Find("#btn-test-tts").ClickAsync(new MouseEventArgs());

        await apiClient.Received(1).TestAdminAiTtsAsync(
            "Hello! Welcome to Errify. Practice makes progress.",
            "nova",
            false,
            "OpenAI",
            "https://api.openai.com/v1/",
            null,
            "tts-1",
            Arg.Any<CancellationToken>());

        AngleSharp.Dom.IElement diag = cut.Find("#tts-test-diagnostic");
        diag.ClassList.Should().Contain("diag-ok");
        diag.TextContent.Should().Contain("audio/wav");
        diag.TextContent.Should().Contain("FakeAiAudioGenerator");

        AngleSharp.Dom.IElement audio = cut.Find("audio.tts-test-audio");
        audio.GetAttribute("src").Should().BeNull();

        Bunit.JSRuntimeInvocation loadInvocation = ctx.JSInterop.Invocations
            .Should().ContainSingle(inv => inv.Identifier == "errifyAudio.loadBase64")
            .Subject;
        loadInvocation.Arguments.Should().Contain(sampleBase64);
        loadInvocation.Arguments.Should().Contain("audio/wav");

        AngleSharp.Dom.IElement replayButton = cut.Find(".tts-audio-player-box button");
        await replayButton.ClickAsync(new MouseEventArgs());
        ctx.JSInterop.Invocations.Should().Contain(inv => inv.Identifier == "errifyAudio.replay");
    }
}
