using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Errify.UserProfile.Application.Abstractions;
using Errify.UserProfile.Application.Models;
using Errify.UserProfile.Domain.ValueObjects;
using UserProfileEntity = Errify.UserProfile.Domain.Entities.UserProfile;

namespace Errify.UserProfile.Application.Commands.UpdateMyPrivacy;

public sealed record UpdateMyPrivacyCommand(
    Guid UserId,
    bool ProfilePublic,
    bool ShowFavoriteMistakes,
    bool ShowTitles,
    bool LeaderboardOptIn) : IRequest<Result<UserProfileDto>>;

public sealed class UpdateMyPrivacyCommandHandler
    : IRequestHandler<UpdateMyPrivacyCommand, Result<UserProfileDto>>
{
    private readonly IUserProfileRepository _repository;
    private readonly IUserProfileUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public UpdateMyPrivacyCommandHandler(
        IUserProfileRepository repository,
        IUserProfileUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<UserProfileDto>> HandleAsync(
        UpdateMyPrivacyCommand request,
        CancellationToken cancellationToken = default)
    {
        UserProfileEntity? profile = await _repository
            .FindByUserIdAsync(request.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (profile is null)
        {
            return Result.Failure<UserProfileDto>(UserProfileErrors.NotFound);
        }

        var privacySettings = new UserPrivacySettings(
            request.ProfilePublic,
            request.ShowFavoriteMistakes,
            request.ShowTitles,
            request.LeaderboardOptIn);

        profile.UpdatePrivacy(privacySettings, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(UserProfileDto.FromEntity(profile));
    }
}
