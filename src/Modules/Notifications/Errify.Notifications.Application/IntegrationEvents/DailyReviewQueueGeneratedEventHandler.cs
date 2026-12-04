using System.Globalization;
using Errify.AdaptiveLearning.Contracts;
using Errify.Notifications.Application.Abstractions;
using Errify.Notifications.Domain.Enums;
using Errify.SharedKernel.Messaging;

namespace Errify.Notifications.Application.IntegrationEvents;

public sealed class DailyReviewQueueGeneratedEventHandler
    : INotificationHandler<DailyReviewQueueGeneratedEvent>
{
    private readonly INotificationRepository _repository;
    private readonly INotificationUnitOfWork _unitOfWork;
    private readonly IRealTimeNotificationSender _realTimeSender;
    private readonly TimeProvider _timeProvider;
    private readonly IEmailNotificationSender? _emailSender;

    public DailyReviewQueueGeneratedEventHandler(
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
        DailyReviewQueueGeneratedEvent notification,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notification);

        string dateFormatted = notification.ReviewDate.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
        string message = $"Hệ thống đã chuẩn bị {notification.QuestionCount} câu hỏi ôn tập cá nhân hóa cho ngày {dateFormatted}.";

        return NotificationDeliveryHelper.PersistAndPushAsync(
            _repository,
            _unitOfWork,
            _realTimeSender,
            _timeProvider,
            notification.UserId,
            "Lộ trình ôn tập hôm nay đã sẵn sàng",
            message,
            NotificationType.AdaptiveLearning,
            cancellationToken,
            _emailSender,
            "/review",
            "Bắt đầu ôn tập ngay");
    }
}
