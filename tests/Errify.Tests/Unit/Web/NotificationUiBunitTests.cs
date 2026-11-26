using Bunit;
using Errify.Web.Components.Shared;
using Errify.Web.Models;
using Errify.Web.Services.Api;
using Errify.Web.Services.Notifications;
using FluentAssertions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Errify.Tests.Unit.Web;

[Trait("Category", "Unit")]
[Trait("Invariant", "INV-01")]
public sealed class NotificationUiBunitTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 26, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task NotificationBell_ShouldUpdateBadgeOnSignalREvent_ToggleDropdown_AndCloseOnEscape()
    {
        using var ctx = new TestContext();
        Guid userId = Guid.NewGuid();

        NotificationViewModel initialUnread = new(
            Guid.NewGuid(),
            userId,
            "Nhắc nhở ôn tập",
            "Bạn có 10 câu hỏi ôn tập hôm nay.",
            NotificationTypeView.AdaptiveLearning,
            IsRead: false,
            FixedNow,
            ReadAtUtc: null);

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetNotificationsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<IReadOnlyList<NotificationViewModel>>.Success([initialUnread], 200));

        var hubClient = new FakeNotificationHubClient();
        ctx.Services.AddSingleton(apiClient);
        ctx.Services.AddSingleton<INotificationHubClient>(hubClient);

        IRenderedComponent<NotificationBell> cut = ctx.RenderComponent<NotificationBell>();

        hubClient.StartCallCount.Should().Be(1);
        hubClient.SubscriberCount.Should().Be(1);
        cut.Find(".notif-badge").TextContent.Trim().Should().Be("1");

        // Push a new real-time notification via SignalR event
        NotificationViewModel pushed = new(
            Guid.NewGuid(),
            userId,
            "Streak của bạn sắp mất!",
            "Hãy hoàn thành 1 bài luyện tập hôm nay.",
            NotificationTypeView.Gamification,
            IsRead: false,
            FixedNow.AddMinutes(1),
            ReadAtUtc: null);

        hubClient.SimulateReceive(pushed);

        cut.WaitForAssertion(() =>
        {
            cut.Find(".notif-badge").TextContent.Trim().Should().Be("2");
        });

        // Click bell button -> dropdown opens
        await cut.Find(".notif-bell-btn").ClickAsync(new MouseEventArgs());
        cut.Find(".notif-bell-btn").GetAttribute("aria-expanded").Should().Be("true");
        cut.Find(".notif-dropdown").GetAttribute("role").Should().Be("menu");

        // Press Escape -> dropdown closes
        await cut.Find(".notif-bell-wrapper").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });
        cut.Find(".notif-bell-btn").GetAttribute("aria-expanded").Should().Be("false");
        cut.FindAll(".notif-dropdown").Should().BeEmpty();

        await cut.Instance.DisposeAsync();
    }

    [Fact]
    public async Task NotificationBell_WhenItemClicked_ShouldMarkAsReadDecrementBadgeAndNavigate()
    {
        using var ctx = new TestContext();
        Guid userId = Guid.NewGuid();
        Guid notificationId = Guid.NewGuid();

        NotificationViewModel unread = new(
            notificationId,
            userId,
            "Lộ trình ôn tập hôm nay đã sẵn sàng",
            "Hệ thống đã chuẩn bị 12 câu hỏi.",
            NotificationTypeView.AdaptiveLearning,
            IsRead: false,
            FixedNow,
            ReadAtUtc: null);

        NotificationViewModel read = unread with { IsRead = true, ReadAtUtc = FixedNow.AddMinutes(2) };

        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetNotificationsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<IReadOnlyList<NotificationViewModel>>.Success([unread], 200));
        apiClient.MarkNotificationAsReadAsync(notificationId, Arg.Any<CancellationToken>())
            .Returns(ApiResult<NotificationViewModel>.Success(read, 200));

        var hubClient = new FakeNotificationHubClient();
        ctx.Services.AddSingleton(apiClient);
        ctx.Services.AddSingleton<INotificationHubClient>(hubClient);

        IRenderedComponent<NotificationBell> cut = ctx.RenderComponent<NotificationBell>();
        cut.Find(".notif-badge").TextContent.Trim().Should().Be("1");

        await cut.Find(".notif-bell-btn").ClickAsync(new MouseEventArgs());
        await cut.Find(".notif-item").ClickAsync(new MouseEventArgs());

        await apiClient.Received(1).MarkNotificationAsReadAsync(notificationId, Arg.Any<CancellationToken>());
        cut.FindAll(".notif-badge").Should().BeEmpty();

        NavigationManager nav = ctx.Services.GetRequiredService<NavigationManager>();
        nav.Uri.Should().EndWith("/review");

        await cut.Instance.DisposeAsync();
    }

    [Fact]
    public async Task ToastContainer_ShouldRenderAriaLivePolite_DisplayIncomingToast_AndDismissOnClick()
    {
        using var ctx = new TestContext();
        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        var hubClient = new FakeNotificationHubClient();
        ctx.Services.AddSingleton(apiClient);
        ctx.Services.AddSingleton<INotificationHubClient>(hubClient);

        IRenderedComponent<ToastContainer> cut = ctx.RenderComponent<ToastContainer>();

        AngleSharp.Dom.IElement region = cut.Find("section.toast-stack");
        region.GetAttribute("role").Should().Be("status");
        region.GetAttribute("aria-live").Should().Be("polite");

        NotificationViewModel incoming = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Đến giờ ôn tập!",
            "Bạn có 12 câu hỏi cá nhân hóa.",
            NotificationTypeView.AdaptiveLearning,
            IsRead: false,
            FixedNow,
            ReadAtUtc: null);

        hubClient.SimulateReceive(incoming);

        cut.WaitForAssertion(() =>
        {
            cut.FindAll(".errify-toast").Should().ContainSingle();
            cut.Find(".toast-title").TextContent.Should().Contain("Đến giờ ôn tập!");
        });

        await cut.Find(".toast-close-btn").ClickAsync(new MouseEventArgs());
        cut.FindAll(".errify-toast").Should().BeEmpty();

        await cut.Instance.DisposeAsync();
    }

    [Fact]
    public async Task BellAndToast_WhenDisposed_ShouldUnsubscribeAllEventListenersAndPreventMemoryLeaks()
    {
        using var ctx = new TestContext();
        IErrifyApiClient apiClient = Substitute.For<IErrifyApiClient>();
        apiClient.GetNotificationsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(ApiResult<IReadOnlyList<NotificationViewModel>>.Success(Array.Empty<NotificationViewModel>(), 200));

        var hubClient = new FakeNotificationHubClient();
        ctx.Services.AddSingleton(apiClient);
        ctx.Services.AddSingleton<INotificationHubClient>(hubClient);

        IRenderedComponent<NotificationBell> bell = ctx.RenderComponent<NotificationBell>();
        IRenderedComponent<ToastContainer> toasts = ctx.RenderComponent<ToastContainer>();

        hubClient.SubscriberCount.Should().Be(2);

        await bell.Instance.DisposeAsync();
        await toasts.Instance.DisposeAsync();
        // Idempotent second disposal must also remain safe
        await bell.Instance.DisposeAsync();
        await toasts.Instance.DisposeAsync();

        hubClient.SubscriberCount.Should().Be(0);

        // Emitting after disposal must not throw or touch disposed components
        NotificationViewModel lateEvent = new(
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Sự kiện trễ",
            "Không được phép lỗi sau dispose.",
            NotificationTypeView.System,
            IsRead: false,
            FixedNow,
            ReadAtUtc: null);

        Action emitAfterDispose = () => hubClient.SimulateReceive(lateEvent);
        emitAfterDispose.Should().NotThrow();
    }

    private sealed class FakeNotificationHubClient : INotificationHubClient
    {
        private event Action<NotificationViewModel>? Listeners;

        public int SubscriberCount { get; private set; }

        public int StartCallCount { get; private set; }

        public bool IsConnected { get; private set; }

        public event Action<NotificationViewModel>? OnNotificationReceived
        {
            add
            {
                Listeners += value;
                SubscriberCount++;
            }
            remove
            {
                Listeners -= value;
                SubscriberCount = Math.Max(0, SubscriberCount - 1);
            }
        }

        public Task StartAsync(CancellationToken cancellationToken = default)
        {
            StartCallCount++;
            IsConnected = true;
            return Task.CompletedTask;
        }

        public Task StopAsync(CancellationToken cancellationToken = default)
        {
            IsConnected = false;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync()
        {
            IsConnected = false;
            Listeners = null;
            return ValueTask.CompletedTask;
        }

        public void SimulateReceive(NotificationViewModel notification)
        {
            Listeners?.Invoke(notification);
        }
    }
}
