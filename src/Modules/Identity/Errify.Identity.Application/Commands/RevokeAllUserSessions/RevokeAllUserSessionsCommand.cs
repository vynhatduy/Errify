using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Commands.RevokeOtherSessions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.RevokeAllUserSessions;

public sealed record RevokeAllUserSessionsCommand(
    Guid UserId,
    string Reason = "Revoked by admin") : IRequest<Result<RevokeSessionsResponse>>;

public sealed class RevokeAllUserSessionsCommandHandler
    : IRequestHandler<RevokeAllUserSessionsCommand, Result<RevokeSessionsResponse>>
{
    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly ISessionValidationService? _sessionValidationService;

    public RevokeAllUserSessionsCommandHandler(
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
        RevokeAllUserSessionsCommand request,
        CancellationToken cancellationToken = default)
    {
        if (request.UserId == Guid.Empty)
        {
            return Result.Failure<RevokeSessionsResponse>(IdentityErrors.UserNotFound);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        string reason = string.IsNullOrWhiteSpace(request.Reason)
            ? "Revoked by admin"
            : request.Reason.Trim();

        await _repository.RevokeAllUserRefreshTokensAsync(request.UserId, now, reason, cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<Guid> revokedSessionIds = await _repository
            .RevokeAllUserSessionsAsync(request.UserId, now, reason, cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _sessionValidationService?.InvalidateSessions(revokedSessionIds);

        return Result.Success(new RevokeSessionsResponse(revokedSessionIds.Count));
    }
}
