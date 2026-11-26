using System.Net;
using System.Text;
using Bunit;
using Errify.Web.Components.Shared;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using NSubstitute;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
[Trait("Invariant", "INV-01")]
public sealed class MicButtonBunitTests
{
    [Fact]
    public async Task ErrifyApiClient_TranscribeSpeechAsync_ShouldSendMultipartAndReturnTranscript()
    {
        string? capturedPath = null;
        string? capturedMediaType = null;

        using var handler = new MultipartStubHttpMessageHandler(request =>
        {
            capturedPath = request.RequestUri?.AbsolutePath;
            capturedMediaType = request.Content?.Headers.ContentType?.MediaType;
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("{\"text\":\"She walks every day.\",\"language\":\"en\"}", Encoding.UTF8, "application/json")
            };
        });

        using var httpClient = new HttpClient(handler)
        {
            BaseAddress = new Uri("http://localhost:5000")
        };

        var apiClient = new ErrifyApiClient(httpClient);
        ApiResult<TranscribedSpeechViewModel> result = await apiClient.TranscribeSpeechAsync(
            [0x01, 0x02, 0x03],
            "recording.webm",
            "audio/webm",
            "en",
            CancellationToken.None);

        result.IsSuccess.Should().BeTrue();
        result.Value!.Text.Should().Be("She walks every day.");
        capturedPath.Should().Be("/api/v1/audio/stt");
        capturedMediaType.Should().Be("multipart/form-data");
    }

    [Fact]
    public void MicButton_StartStopFlow_ShouldTransitionStatesAndEmitTranscribedText()
    {
        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.TranscribeSpeechAsync(
                Arg.Any<byte[]>(),
                "recording.webm",
                "audio/webm",
                "en",
                Arg.Any<CancellationToken>())
            .Returns(ApiResult<TranscribedSpeechViewModel>.Success(
                new TranscribedSpeechViewModel("She walks to school.", "en"),
                200));

        using var ctx = new TestContext();
        ctx.Services.AddSingleton(apiClient);
        ctx.JSInterop.Setup<bool>("errifyRecorder.isSupported").SetResult(true);
        ctx.JSInterop.Setup<bool>("errifyRecorder.start", _ => true).SetResult(true);
        ctx.JSInterop.Setup<RecordedAudioPayload?>("errifyRecorder.stop", _ => true)
            .SetResult(new RecordedAudioPayload([0x10, 0x20, 0x30], "audio/webm", "recording.webm"));
        ctx.JSInterop.SetupVoid("errifyRecorder.dispose", _ => true).SetVoidResult();

        string? receivedText = null;
        IRenderedComponent<MicButton> cut = ctx.RenderComponent<MicButton>(parameters => parameters
            .Add(p => p.Language, "en")
            .Add(p => p.AriaLabel, "Nhấn để thu âm")
            .Add(p => p.OnTranscribed, text => receivedText = text));

        // 1. Click to start recording
        cut.Find("button").Click();

        AngleSharp.Dom.IElement recordingBtn = cut.Find("button");
        recordingBtn.GetAttribute("aria-pressed").Should().Be("true");
        recordingBtn.ClassList.Should().Contain("mic-recording");

        // 2. Click to stop recording and transcribe via Backend
        cut.Find("button").Click();

        cut.WaitForAssertion(() =>
        {
            receivedText.Should().Be("She walks to school.");
            AngleSharp.Dom.IElement idleBtn = cut.Find("button");
            idleBtn.GetAttribute("aria-pressed").Should().Be("false");
            idleBtn.ClassList.Should().NotContain("mic-recording");
        });
    }

    [Fact]
    public void MicButton_WhenBrowserUnsupportedOrPermissionDenied_ShouldDisableAndShowAlert()
    {
        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();

        // Case A: Browser does not support MediaRecorder
        using (var unsupportedCtx = new TestContext())
        {
            unsupportedCtx.Services.AddSingleton(apiClient);
            unsupportedCtx.JSInterop.Setup<bool>("errifyRecorder.isSupported").SetResult(false);
            unsupportedCtx.JSInterop.SetupVoid("errifyRecorder.dispose", _ => true).SetVoidResult();

            IRenderedComponent<MicButton> cut = unsupportedCtx.RenderComponent<MicButton>();

            cut.WaitForAssertion(() =>
            {
                cut.Find("button").HasAttribute("disabled").Should().BeTrue();
                cut.Find("[role=\"alert\"]").TextContent.Should().Contain("không hỗ trợ");
            });
        }

        // Case B: User denies microphone permission
        using (var deniedCtx = new TestContext())
        {
            deniedCtx.Services.AddSingleton(apiClient);
            deniedCtx.JSInterop.Setup<bool>("errifyRecorder.isSupported").SetResult(true);
            deniedCtx.JSInterop.Setup<bool>("errifyRecorder.start", _ => true)
                .SetException(new JSException("NotAllowedError: Permission denied"));
            deniedCtx.JSInterop.SetupVoid("errifyRecorder.dispose", _ => true).SetVoidResult();

            IRenderedComponent<MicButton> cut = deniedCtx.RenderComponent<MicButton>();
            cut.Find("button").Click();

            cut.WaitForAssertion(() =>
            {
                cut.Find("button").HasAttribute("disabled").Should().BeTrue();
                cut.Find("[role=\"alert\"]").TextContent.Should().Contain("quyền truy cập Micro");
            });
        }
    }

    [Fact]
    public async Task MicButton_WhenDisposed_ShouldInvokeJsDisposeToPreventMemoryLeak()
    {
        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();

        using var ctx = new TestContext();
        ctx.Services.AddSingleton(apiClient);
        ctx.JSInterop.Setup<bool>("errifyRecorder.isSupported").SetResult(true);
        ctx.JSInterop.Setup<bool>("errifyRecorder.start", _ => true).SetResult(true);
        ctx.JSInterop.SetupVoid("errifyRecorder.dispose", _ => true).SetVoidResult();

        IRenderedComponent<MicButton> cut = ctx.RenderComponent<MicButton>();
        cut.Find("button").Click();

        await cut.Instance.DisposeAsync();

        ctx.JSInterop.Invocations.Should().Contain(inv => inv.Identifier == "errifyRecorder.dispose");
    }

    [Fact]
    public void WebGuardrail_MicButtonAndAudioRecorder_MustPreventLeaksAndObeyInv01()
    {
        string webRoot = Path.Combine(FindSolutionRoot(), "src", "Host", "Errify.Web");
        string razorPath = Path.Combine(webRoot, "Components", "Shared", "MicButton.razor");
        string jsPath = Path.Combine(webRoot, "wwwroot", "js", "audioRecorder.js");

        File.Exists(razorPath).Should().BeTrue();
        File.Exists(jsPath).Should().BeTrue();

        string razor = File.ReadAllText(razorPath);
        razor.Should().Contain("@implements IAsyncDisposable");
        razor.Should().Contain("@onkeydown:stopPropagation");
        razor.Should().Contain("aria-label");
        razor.Should().NotContain("localStorage");
        razor.Should().NotContain("sessionStorage");

        string js = File.ReadAllText(jsPath);
        js.Should().Contain("getTracks");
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

    private sealed class MultipartStubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public MultipartStubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(_responder(request));
        }
    }
}
