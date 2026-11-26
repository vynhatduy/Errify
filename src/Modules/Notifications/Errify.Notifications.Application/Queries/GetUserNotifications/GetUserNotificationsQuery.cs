using Errify.Notifications.Application.Abstractions;
using Errify.Notifications.Application.Errors;
using Errify.Notifications.Application.Models;
using Errify.Notifications.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Notifications.Application.Queries.GetUserNotifications;

public sealed record GetUserNotificationsQuery(
    Guid UserId,
    int Limit = 50) : IRequest<Result<IReadOnlyList<NotificationDto>>>;

public sealed class GetUserNotificationsQueryHandler
    : IRequestHandler<GetUserNotificationsQuery, Result<IReadOnlyList<NotificationDto>>>
{
    private const int MinLimit = 1;
    private const int MaxLimit = 100;

    private readonly INotificationRepository _repository;

    public GetUserNotificationsQueryHandler(INotificationRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<IReadOnlyList<NotificationDto>>> HandleAsync(
        GetUserNotificationsQuery request,
        CancellationToken cancellationToken = default)
    {
        if (request.Limit < MinLimit || request.Limit > MaxLimit)
        {
            return Result.Failure<IReadOnlyList<NotificationDto>>(NotificationErrors.InvalidLimit);
        }

        IReadOnlyList<NotificationRecord> records = await _repository
            .GetByUserIdAsync(request.UserId, request.Limit, cancellationToken)
            .ConfigureAwait(false);

        IReadOnlyList<NotificationDto> dtos = records
            .Select(static r => r.ToDto())
            .ToList();

        return Result.Success(dtos);
    }
}
