using Errify.Identity.Application.Abstractions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.RevokeOtherSessions;

public sealed record RevokeOtherSessionsCommand(
    Guid UserId,
    Guid CurrentSessionId,
    string Reason = "Signed out other sessions") : IRequest<Result<RevokeSessionsResponse>>;

public sealed record RevokeSessionsResponse(int RevokedCount);

public sealed class RevokeOtherSessionsCommandHandler
    : IRequestHandler<RevokeOtherSessionsCommand, Result<RevokeSessionsResponse>>
{
    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly ISessionValidationService? _sessionValidationService;

    public RevokeOtherSessionsCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork,
        TimeProvider? timeProvider = null,
        ISessionValidationService? sessionValidationService = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _sessionValidationService = sessionValidationService;
    }

    public async Task<Result<RevokeSessionsResponse>> HandleAsync(
        RevokeOtherSessionsCommand request,
        CancellationToken cancellationToken = default)
    {
        if (request.UserId == Guid.Empty)
        {
            return Result.Failure<RevokeSessionsResponse>(IdentityErrors.UserNotFound);
        }

        if (request.CurrentSessionId == Guid.Empty)
        {
            return Result.Failure<RevokeSessionsResponse>(IdentityErrors.CurrentSessionRequired);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        string reason = string.IsNullOrWhiteSpace(request.Reason)
            ? "Signed out other sessions"
            : request.Reason.Trim();

        IReadOnlyList<Guid> revokedSessionIds = await _repository
            .RevokeOtherUserSessionsAsync(request.UserId, request.CurrentSessionId, now, reason, cancellationToken)
            .ConfigureAwait(false);

        if (revokedSessionIds.Count > 0)
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            _sessionValidationService?.InvalidateSessions(revokedSessionIds);
        }

        return Result.Success(new RevokeSessionsResponse(revokedSessionIds.Count));
    }
}
