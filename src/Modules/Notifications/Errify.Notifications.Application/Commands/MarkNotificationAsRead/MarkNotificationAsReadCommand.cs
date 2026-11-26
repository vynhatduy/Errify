using Errify.Notifications.Application.Abstractions;
using Errify.Notifications.Application.Errors;
using Errify.Notifications.Application.Models;
using Errify.Notifications.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Notifications.Application.Commands.MarkNotificationAsRead;

public sealed record MarkNotificationAsReadCommand(
    Guid NotificationId,
    Guid UserId) : IRequest<Result<NotificationDto>>;

public sealed class MarkNotificationAsReadCommandHandler
    : IRequestHandler<MarkNotificationAsReadCommand, Result<NotificationDto>>
{
    private readonly INotificationRepository _repository;
    private readonly INotificationUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public MarkNotificationAsReadCommandHandler(
        INotificationRepository repository,
        INotificationUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<NotificationDto>> HandleAsync(
        MarkNotificationAsReadCommand request,
        CancellationToken cancellationToken = default)
    {
        NotificationRecord? record = await _repository
            .FindByIdForUserAsync(request.NotificationId, request.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (record is null)
        {
            return Result.Failure<NotificationDto>(NotificationErrors.NotFound);
        }

        record.MarkAsRead(_timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(record.ToDto());
    }
}
