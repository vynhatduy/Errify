using System.Security.Claims;
using Errify.AdaptiveLearning.Contracts;
using Errify.Gamification.Contracts;
using Errify.Notifications.Application.Abstractions;
using Errify.Notifications.Application.Commands.MarkNotificationAsRead;
using Errify.Notifications.Application.Errors;
using Errify.Notifications.Application.IntegrationEvents;
using Errify.Notifications.Application.Models;
using Errify.Notifications.Application.Queries.GetUserNotifications;
using Errify.Notifications.Domain.Entities;
using Errify.Notifications.Domain.Enums;
using Errify.Notifications.Infrastructure.SignalR;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Results;
using FluentAssertions;
using Microsoft.AspNetCore.Connections;
using Microsoft.AspNetCore.Connections.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Errify.Tests.Unit.Notifications;

[Trait("Category", "Unit")]
public sealed class NotificationsModuleTests
{
    private static readonly DateTimeOffset FixedNow = new(2026, 11, 26, 14, 0, 0, TimeSpan.Zero);

    [Fact]
    public void NotificationRecord_CreateAndMarkAsRead_ShouldEnforceInvariantsAndIdempotency()
    {
        Guid userId = Guid.NewGuid();
        NotificationRecord record = NotificationRecord.Create(
            Guid.NewGuid(),
            userId,
            "  Tiêu đề thông báo  ",
            "  Nội dung thông báo  ",
            NotificationType.System,
            FixedNow);

        record.Title.Should().Be("Tiêu đề thông báo");
        record.Message.Should().Be("Nội dung thông báo");
        record.IsRead.Should().BeFalse();
        record.ReadAtUtc.Should().BeNull();

        DateTimeOffset firstRead = FixedNow.AddMinutes(5);
        DateTimeOffset secondRead = FixedNow.AddMinutes(10);
        record.MarkAsRead(firstRead);
        record.MarkAsRead(secondRead);

        record.IsRead.Should().BeTrue();
        record.ReadAtUtc.Should().Be(firstRead);

        Action emptyTitle = () => NotificationRecord.Create(
            Guid.NewGuid(),
            userId,
            "   ",
            "Valid",
            NotificationType.System,
            FixedNow);

        emptyTitle.Should().Throw<DomainException>()
            .Which.Error.Code.Should().Be("Notifications.InvalidTitle");
    }

    [Fact]
    public async Task DailyReviewQueueGeneratedEventHandler_ShouldPersistNotificationAndPushViaRealTimeSender()
    {
        INotificationRepository repository = Substitute.For<INotificationRepository>();
        INotificationUnitOfWork unitOfWork = Substitute.For<INotificationUnitOfWork>();
        IRealTimeNotificationSender realTimeSender = Substitute.For<IRealTimeNotificationSender>();
        IEmailNotificationSender emailSender = Substitute.For<IEmailNotificationSender>();
        TimeProvider timeProvider = CreateFixedTimeProvider(FixedNow);

        NotificationRecord? savedRecord = null;
        await repository.AddAsync(
            Arg.Do<NotificationRecord>(r => savedRecord = r),
            Arg.Any<CancellationToken>());

        NotificationDto? pushedDto = null;
        await realTimeSender.SendToUserAsync(
            Arg.Any<Guid>(),
            Arg.Do<NotificationDto>(dto => pushedDto = dto),
            Arg.Any<CancellationToken>());

        var handler = new DailyReviewQueueGeneratedEventHandler(
            repository,
            unitOfWork,
            realTimeSender,
            timeProvider,
            emailSender);

        Guid userId = Guid.NewGuid();
        var integrationEvent = new DailyReviewQueueGeneratedEvent(
            Guid.NewGuid(),
            Guid.NewGuid(),
            userId,
            new DateOnly(2026, 11, 26),
            12,
            FixedNow.AddSeconds(-5));

        await handler.HandleAsync(integrationEvent, CancellationToken.None);

        await repository.Received(1).AddAsync(Arg.Any<NotificationRecord>(), CancellationToken.None);
        await unitOfWork.Received(1).SaveChangesAsync(CancellationToken.None);
        await realTimeSender.Received(1).SendToUserAsync(userId, Arg.Any<NotificationDto>(), CancellationToken.None);

        savedRecord.Should().NotBeNull();
        savedRecord!.UserId.Should().Be(userId);
        savedRecord.Type.Should().Be(NotificationType.AdaptiveLearning);
        savedRecord.IsRead.Should().BeFalse();
        savedRecord.Message.Should().Contain("12");
        savedRecord.Message.Should().Contain("26/11/2026");

        pushedDto.Should().NotBeNull();
        pushedDto!.Id.Should().Be(savedRecord.Id);
        pushedDto.Type.Should().Be(NotificationType.AdaptiveLearning);
    }

    [Fact]
    public async Task StreakAtRiskEventHandler_ShouldPersistNotificationAndPushViaRealTimeSender()
    {
        INotificationRepository repository = Substitute.For<INotificationRepository>();
        INotificationUnitOfWork unitOfWork = Substitute.For<INotificationUnitOfWork>();
        IRealTimeNotificationSender realTimeSender = Substitute.For<IRealTimeNotificationSender>();
        IEmailNotificationSender emailSender = Substitute.For<IEmailNotificationSender>();
        TimeProvider timeProvider = CreateFixedTimeProvider(FixedNow);

        NotificationRecord? savedRecord = null;
        await repository.AddAsync(
            Arg.Do<NotificationRecord>(r => savedRecord = r),
            Arg.Any<CancellationToken>());

        var handler = new StreakAtRiskEventHandler(
            repository,
            unitOfWork,
            realTimeSender,
            timeProvider,
            emailSender);

        Guid userId = Guid.NewGuid();
        var integrationEvent = new StreakAtRiskEvent(
            Guid.NewGuid(),
            userId,
            7,
            FixedNow.AddSeconds(-3));

        await handler.HandleAsync(integrationEvent, CancellationToken.None);

        await repository.Received(1).AddAsync(Arg.Any<NotificationRecord>(), CancellationToken.None);
        await unitOfWork.Received(1).SaveChangesAsync(CancellationToken.None);
        await realTimeSender.Received(1).SendToUserAsync(
            userId,
            Arg.Is<NotificationDto>(d => d.Type == NotificationType.Gamification && d.Message.Contains("7")),
            CancellationToken.None);

        savedRecord.Should().NotBeNull();
        savedRecord!.Type.Should().Be(NotificationType.Gamification);
        await emailSender.Received(1).SendNotificationEmailAsync(
            userId,
            "Chuỗi ngày học sắp gián đoạn!",
            Arg.Is<string>(m => m.Contains("7")),
            NotificationType.Gamification,
            "/practice",
            "Vào học ngay",
            CancellationToken.None);
        savedRecord.CreatedAtUtc.Should().Be(FixedNow);
    }

    [Fact]
    public async Task GetUserNotificationsAndMarkAsRead_ShouldValidateLimitsAndEnforceOwnership()
    {
        Guid userId = Guid.NewGuid();
        Guid notificationId = Guid.NewGuid();
        NotificationRecord existing = NotificationRecord.Create(
            notificationId,
            userId,
            "Nhắc nhở",
            "Bạn có bài ôn tập.",
            NotificationType.System,
            FixedNow);

        INotificationRepository repository = Substitute.For<INotificationRepository>();
        INotificationUnitOfWork unitOfWork = Substitute.For<INotificationUnitOfWork>();
        TimeProvider timeProvider = CreateFixedTimeProvider(FixedNow.AddMinutes(3));

        repository.GetByUserIdAsync(userId, 50, Arg.Any<CancellationToken>())
            .Returns([existing]);
        repository.FindByIdForUserAsync(notificationId, userId, Arg.Any<CancellationToken>())
            .Returns(existing);

        var queryHandler = new GetUserNotificationsQueryHandler(repository);
        Result<IReadOnlyList<NotificationDto>> invalidLimit = await queryHandler.HandleAsync(
            new GetUserNotificationsQuery(userId, 0));
        invalidLimit.IsFailure.Should().BeTrue();
        invalidLimit.Error.Should().Be(NotificationErrors.InvalidLimit);

        Result<IReadOnlyList<NotificationDto>> listResult = await queryHandler.HandleAsync(
            new GetUserNotificationsQuery(userId, 50));
        listResult.IsSuccess.Should().BeTrue();
        listResult.Value.Should().ContainSingle(n => n.Id == notificationId && !n.IsRead);

        var markHandler = new MarkNotificationAsReadCommandHandler(repository, unitOfWork, timeProvider);
        Result<NotificationDto> notFound = await markHandler.HandleAsync(
            new MarkNotificationAsReadCommand(notificationId, Guid.NewGuid()));
        notFound.IsFailure.Should().BeTrue();
        notFound.Error.Should().Be(NotificationErrors.NotFound);

        Result<NotificationDto> marked = await markHandler.HandleAsync(
            new MarkNotificationAsReadCommand(notificationId, userId));
        marked.IsSuccess.Should().BeTrue();
        marked.Value.IsRead.Should().BeTrue();
        marked.Value.ReadAtUtc.Should().Be(FixedNow.AddMinutes(3));
        await unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void SubClaimUserIdProvider_ShouldResolveSubClaimAndFallbackToNameIdentifier()
    {
        var provider = new SubClaimUserIdProvider();
        string expectedSub = Guid.NewGuid().ToString();
        string expectedNameId = Guid.NewGuid().ToString();

        HubConnectionContext subConnection = CreateHubConnection(new ClaimsPrincipal(
            new ClaimsIdentity([new Claim("sub", expectedSub), new Claim(ClaimTypes.NameIdentifier, expectedNameId)])));

        HubConnectionContext fallbackConnection = CreateHubConnection(new ClaimsPrincipal(
            new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, expectedNameId)])));

        provider.GetUserId(subConnection).Should().Be(expectedSub);
        provider.GetUserId(fallbackConnection).Should().Be(expectedNameId);
    }

    private static HubConnectionContext CreateHubConnection(ClaimsPrincipal principal)
    {
        var features = new FeatureCollection();
        features.Set<IConnectionUserFeature>(new TestConnectionUserFeature { User = principal });

        ConnectionContext connection = Substitute.For<ConnectionContext>();
        connection.Features.Returns(features);

        return new HubConnectionContext(
            connection,
            new HubConnectionContextOptions(),
            NullLoggerFactory.Instance);
    }

    private sealed class TestConnectionUserFeature : IConnectionUserFeature
    {
        public ClaimsPrincipal? User { get; set; }
    }

    private static TimeProvider CreateFixedTimeProvider(DateTimeOffset utcNow)
    {
        TimeProvider provider = Substitute.For<TimeProvider>();
        provider.GetUtcNow().Returns(utcNow);
        return provider;
    }
}
