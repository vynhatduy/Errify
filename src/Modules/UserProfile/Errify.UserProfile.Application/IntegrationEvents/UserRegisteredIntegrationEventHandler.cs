using Errify.Identity.Contracts;
using Errify.SharedKernel.Messaging;
using Errify.UserProfile.Application.Abstractions;
using UserProfileEntity = Errify.UserProfile.Domain.Entities.UserProfile;

namespace Errify.UserProfile.Application.IntegrationEvents;

public sealed class UserRegisteredIntegrationEventHandler : INotificationHandler<UserRegisteredIntegrationEvent>
{
    private readonly IUserProfileRepository _repository;
    private readonly IUserProfileUnitOfWork _unitOfWork;

    public UserRegisteredIntegrationEventHandler(
        IUserProfileRepository repository,
        IUserProfileUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task HandleAsync(
        UserRegisteredIntegrationEvent notification,
        CancellationToken cancellationToken = default)
    {
        UserProfileEntity? existing = await _repository
            .FindByUserIdAsync(notification.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            return;
        }

        var profile = UserProfileEntity.CreateDefault(notification.UserId, notification.OccurredOnUtc);
        await _repository.AddAsync(profile, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }
}
