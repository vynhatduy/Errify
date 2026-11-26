using System.Net;
using System.Runtime.CompilerServices;
using System.Text;
using Bunit;
using Errify.Web.Components.Shared;
using Errify.Web.Services.Api;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
[Trait("Invariant", "INV-01")]
public sealed class AiTutorChatBunitTests
{
    [Fact]
    public async Task ErrifyApiClient_StreamTutorChatAsync_ShouldParseSseChunksViaResponseHeadersRead()
    {
        const string ssePayload =
            "data: **Chú ý:** \n\n" +
            "data: ngôi thứ ba số ít.\n\n" +
            "event: done\n" +
            "data: [DONE]\n\n";

        using var stubHandler = new StreamStubHttpMessageHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(ssePayload, Encoding.UTF8, "text/event-stream")
        });

        using var httpClient = new HttpClient(stubHandler)
        {
            BaseAddress = new Uri("http://localhost:5000")
        };

        var apiClient = new ErrifyApiClient(httpClient);
        var chunks = new List<string>();

        await foreach (string chunk in apiClient.StreamTutorChatAsync(
                           Guid.NewGuid(),
                           Guid.NewGuid(),
                           "Giải thích giúp mình",
                           CancellationToken.None))
        {
            chunks.Add(chunk);
        }

        chunks.Should().Equal("**Chú ý:** ", "ngôi thứ ba số ít.");
    }

    [Fact]
    public void AiTutorChat_WhenStreamSucceeds_ShouldAppendChunksRenderMarkdownAndAnnounceOnComplete()
    {
        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.StreamTutorChatAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => YieldChunksAsync("**Quy tắc:** ", "Thêm -s vào động từ."));

        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<AiTutorChat> cut = ctx.RenderComponent<AiTutorChat>(parameters => parameters
            .Add(p => p.SessionId, Guid.NewGuid())
            .Add(p => p.QuestionId, Guid.NewGuid())
            .Add(p => p.AutoExplainOnOpen, true));

        cut.WaitForAssertion(() =>
        {
            cut.Markup.Should().Contain("<strong>Quy tắc:</strong>");
            cut.Markup.Should().Contain("Thêm -s vào động từ.");

            string liveText = cut.Find("[aria-live=\"polite\"]").TextContent;
            liveText.Should().Contain("Quy tắc:");
            liveText.Should().Contain("Thêm -s vào động từ.");
        });
    }

    [Fact]
    public void AiTutorChat_WhenStreamDisconnectsMidway_ShouldPreservePartialTextAndShowAlert()
    {
        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.StreamTutorChatAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => YieldThenFailAsync("Phần đầu giải thích... "));

        using var ctx = new TestContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(apiClient);

        IRenderedComponent<AiTutorChat> cut = ctx.RenderComponent<AiTutorChat>(parameters => parameters
            .Add(p => p.SessionId, Guid.NewGuid())
            .Add(p => p.QuestionId, Guid.NewGuid())
            .Add(p => p.AutoExplainOnOpen, true));

        cut.WaitForAssertion(() =>
        {
            cut.Markup.Should().Contain("Phần đầu giải thích...");
            cut.Find("[role=\"alert\"]").TextContent.Should().Contain("Kết nối");
        });
    }

    [Fact]
    public async Task AiTutorChat_WhenDisposedWhileStreaming_ShouldCancelStreamToken()
    {
        var started = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var waitRelease = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken capturedToken = CancellationToken.None;

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.StreamTutorChatAsync(
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                capturedToken = callInfo.ArgAt<CancellationToken>(3);
                return WaitUntilCancelledAsync(started, waitRelease, capturedToken);
            });

        using (var ctx = new TestContext())
        {
            ctx.JSInterop.Mode = JSRuntimeMode.Loose;
            ctx.Services.AddSingleton(apiClient);

            ctx.RenderComponent<AiTutorChat>(parameters => parameters
                .Add(p => p.SessionId, Guid.NewGuid())
                .Add(p => p.QuestionId, Guid.NewGuid())
                .Add(p => p.AutoExplainOnOpen, true));

            (await started.Task).Should().BeTrue();
            capturedToken.CanBeCanceled.Should().BeTrue();
        }

        waitRelease.TrySetResult(true);
        capturedToken.IsCancellationRequested.Should().BeTrue();
    }

    [Fact]
    public void WebGuardrail_AiTutorChat_MustObeyInv01AndDisposeProperly()
    {
        string webRoot = Path.Combine(FindSolutionRoot(), "src", "Host", "Errify.Web");
        string chatPath = Path.Combine(webRoot, "Components", "Shared", "AiTutorChat.razor");
        File.Exists(chatPath).Should().BeTrue();

        string chatMarkup = File.ReadAllText(chatPath);
        chatMarkup.Should().Contain("@implements IDisposable");
        chatMarkup.Should().Contain("aria-live=\"polite\"");
        chatMarkup.Should().NotContain("NGỮ CẢNH PHIÊN HỌC");
        chatMarkup.Should().NotContain("TutorPromptBuilder");
        chatMarkup.Should().NotContain("IsCorrect");
        chatMarkup.Should().NotContain("localStorage");
        chatMarkup.Should().NotContain("sessionStorage");
    }

    private static async IAsyncEnumerable<string> YieldChunksAsync(params string[] items)
    {
        foreach (string item in items)
        {
            await Task.Yield();
            yield return item;
        }
    }

    private static async IAsyncEnumerable<string> YieldThenFailAsync(string firstChunk)
    {
        await Task.Yield();
        yield return firstChunk;
        throw new IOException("Stream interrupted");
    }

    private static async IAsyncEnumerable<string> WaitUntilCancelledAsync(
        TaskCompletionSource<bool> started,
        TaskCompletionSource<bool> release,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        started.TrySetResult(true);
        await using CancellationTokenRegistration registration = cancellationToken.Register(
            () => release.TrySetResult(true));
        await release.Task.ConfigureAwait(false);
        yield break;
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

    private sealed class StreamStubHttpMessageHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public StreamStubHttpMessageHandler(Func<HttpRequestMessage, HttpResponseMessage> responder)
        {
            _responder = responder;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(_responder(request));
        }
    }
}
