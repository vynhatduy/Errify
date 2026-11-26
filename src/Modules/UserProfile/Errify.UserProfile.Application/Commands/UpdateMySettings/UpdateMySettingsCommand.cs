using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Errify.UserProfile.Application.Abstractions;
using Errify.UserProfile.Application.Models;
using Errify.UserProfile.Domain.Enums;
using Errify.UserProfile.Domain.ValueObjects;
using UserProfileEntity = Errify.UserProfile.Domain.Entities.UserProfile;

namespace Errify.UserProfile.Application.Commands.UpdateMySettings;

public sealed record UpdateMySettingsCommand(
    Guid UserId,
    string UiLanguage,
    string ExplanationLanguage,
    ToneMode ToneMode,
    DifficultyPreset DifficultyPreset,
    string TimeZone) : IRequest<Result<UserProfileDto>>;

public sealed class UpdateMySettingsCommandHandler
    : IRequestHandler<UpdateMySettingsCommand, Result<UserProfileDto>>
{
    private readonly IUserProfileRepository _repository;
    private readonly IUserProfileUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public UpdateMySettingsCommandHandler(
        IUserProfileRepository repository,
        IUserProfileUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<UserProfileDto>> HandleAsync(
        UpdateMySettingsCommand request,
        CancellationToken cancellationToken = default)
    {
        UserProfileEntity? profile = await _repository
            .FindByUserIdAsync(request.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (profile is null)
        {
            return Result.Failure<UserProfileDto>(UserProfileErrors.NotFound);
        }

        var settings = new UserSettings(
            request.UiLanguage,
            request.ExplanationLanguage,
            request.ToneMode,
            request.DifficultyPreset,
            request.TimeZone);

        profile.UpdateSettings(settings, _timeProvider.GetUtcNow());
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(UserProfileDto.FromEntity(profile));
    }
}
