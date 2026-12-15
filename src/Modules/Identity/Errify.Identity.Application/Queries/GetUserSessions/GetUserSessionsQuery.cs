using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Models;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Queries.GetUserSessions;

public sealed record GetUserSessionsQuery(
    Guid UserId,
    Guid? CurrentSessionId = null) : IRequest<Result<IReadOnlyList<UserSessionDto>>>;

public sealed class GetUserSessionsQueryHandler
    : IRequestHandler<GetUserSessionsQuery, Result<IReadOnlyList<UserSessionDto>>>
{
    private readonly IIdentityRepository _repository;
    private readonly TimeProvider _timeProvider;

    public GetUserSessionsQueryHandler(
        IIdentityRepository repository,
        TimeProvider? timeProvider = null)
    {
        _repository = repository;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<Result<IReadOnlyList<UserSessionDto>>> HandleAsync(
        GetUserSessionsQuery request,
        CancellationToken cancellationToken = default)
    {
        if (request.UserId == Guid.Empty)
        {
            return Result.Failure<IReadOnlyList<UserSessionDto>>(IdentityErrors.UserNotFound);
        }

        IReadOnlyList<UserSession> sessions = await _repository
            .GetUserSessionsAsync(request.UserId, cancellationToken)
            .ConfigureAwait(false);

        DateTimeOffset now = _timeProvider.GetUtcNow();
        IReadOnlyList<UserSessionDto> items = sessions
            .OrderByDescending(s => request.CurrentSessionId.HasValue && s.Id == request.CurrentSessionId.Value)
            .ThenByDescending(s => s.IsActive(now))
            .ThenByDescending(static s => s.LastSeenAtUtc)
            .Select(s => UserSessionDto.FromEntity(s, now, request.CurrentSessionId))
            .ToArray();

        return Result.Success(items);
    }
}
