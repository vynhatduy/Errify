using Errify.Gamification.Contracts;
using Errify.Notifications.Application.Abstractions;
using Errify.Notifications.Domain.Enums;
using Errify.SharedKernel.Messaging;

namespace Errify.Notifications.Application.IntegrationEvents;

public sealed class StreakAtRiskEventHandler
    : INotificationHandler<StreakAtRiskEvent>
{
    private readonly INotificationRepository _repository;
    private readonly INotificationUnitOfWork _unitOfWork;
    private readonly IRealTimeNotificationSender _realTimeSender;
    private readonly TimeProvider _timeProvider;
    private readonly IEmailNotificationSender? _emailSender;

    public StreakAtRiskEventHandler(
        INotificationRepository repository,
        INotificationUnitOfWork unitOfWork,
        IRealTimeNotificationSender realTimeSender,
        TimeProvider timeProvider,
        IEmailNotificationSender? emailSender = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _realTimeSender = realTimeSender;
        _timeProvider = timeProvider;
        _emailSender = emailSender;
    }

    public Task HandleAsync(
        StreakAtRiskEvent notification,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notification);

        string message = $"Bạn đang có chuỗi {notification.CurrentStreak} ngày liên tiếp. Hãy hoàn thành 1 bài luyện tập hôm nay để giữ vững phong độ!";

        return NotificationDeliveryHelper.PersistAndPushAsync(
            _repository,
            _unitOfWork,
            _realTimeSender,
            _timeProvider,
            notification.UserId,
            "Chuỗi ngày học sắp gián đoạn!",
            message,
            NotificationType.Gamification,
            cancellationToken,
            _emailSender,
            "/practice",
            "Vào học ngay");
    }
}
