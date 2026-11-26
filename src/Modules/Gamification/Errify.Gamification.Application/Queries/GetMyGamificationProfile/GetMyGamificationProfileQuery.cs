using Errify.Gamification.Application.Abstractions;
using Errify.Gamification.Application.Models;
using Errify.Gamification.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Gamification.Application.Queries.GetMyGamificationProfile;

public sealed record GetMyGamificationProfileQuery(Guid UserId)
    : IRequest<Result<GamificationProfileDto>>;

public sealed class GetMyGamificationProfileQueryHandler
    : IRequestHandler<GetMyGamificationProfileQuery, Result<GamificationProfileDto>>
{
    private readonly IGamificationProfileRepository _repository;

    public GetMyGamificationProfileQueryHandler(IGamificationProfileRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<GamificationProfileDto>> HandleAsync(
        GetMyGamificationProfileQuery request,
        CancellationToken cancellationToken = default)
    {
        GamificationProfile? profile = await _repository
            .FindByUserIdReadOnlyAsync(request.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (profile is null)
        {
            return Result.Success(new GamificationProfileDto(request.UserId, 0, 0, 0, null));
        }

        return Result.Success(profile.ToDto());
    }
}
