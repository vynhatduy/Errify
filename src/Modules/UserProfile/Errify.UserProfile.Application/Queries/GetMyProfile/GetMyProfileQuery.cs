using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using Errify.UserProfile.Application.Abstractions;
using Errify.UserProfile.Application.Models;
using UserProfileEntity = Errify.UserProfile.Domain.Entities.UserProfile;

namespace Errify.UserProfile.Application.Queries.GetMyProfile;

public sealed record GetMyProfileQuery(Guid UserId) : IRequest<Result<UserProfileDto>>;

public sealed class GetMyProfileQueryHandler : IRequestHandler<GetMyProfileQuery, Result<UserProfileDto>>
{
    private readonly IUserProfileRepository _repository;

    public GetMyProfileQueryHandler(IUserProfileRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<UserProfileDto>> HandleAsync(
        GetMyProfileQuery request,
        CancellationToken cancellationToken = default)
    {
        UserProfileEntity? profile = await _repository
            .FindByUserIdAsync(request.UserId, cancellationToken)
            .ConfigureAwait(false);

        return profile is null
            ? Result.Failure<UserProfileDto>(UserProfileErrors.NotFound)
            : Result.Success(UserProfileDto.FromEntity(profile));
    }
}
