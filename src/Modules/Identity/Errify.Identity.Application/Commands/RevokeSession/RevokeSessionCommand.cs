using Errify.Identity.Application.Abstractions;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using RefreshTokenEntity = Errify.Identity.Domain.Entities.RefreshToken;

namespace Errify.Identity.Application.Commands.RevokeSession;

public sealed record RevokeSessionCommand(
    Guid UserId,
    Guid SessionId,
    Guid? CurrentSessionId = null,
    bool AllowRevokeCurrent = false,
    string Reason = "Revoked by user") : IRequest<Result>;

public sealed class RevokeSessionCommandHandler : IRequestHandler<RevokeSessionCommand, Result>
{
    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly ISessionValidationService? _sessionValidationService;

    public RevokeSessionCommandHandler(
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

    public async Task<Result> HandleAsync(
        RevokeSessionCommand request,
        CancellationToken cancellationToken = default)
    {
        if (request.UserId == Guid.Empty || request.SessionId == Guid.Empty)
        {
            return Result.Failure(IdentityErrors.SessionNotFound);
        }

        if (!request.AllowRevokeCurrent &&
            request.CurrentSessionId.HasValue &&
            request.CurrentSessionId.Value != Guid.Empty &&
            request.SessionId == request.CurrentSessionId.Value)
        {
            return Result.Failure(IdentityErrors.CannotRevokeCurrentSession);
        }

        UserSession? session = await _repository
            .FindUserSessionByIdAsync(request.SessionId, cancellationToken)
            .ConfigureAwait(false);

        if (session is null || session.UserId != request.UserId)
        {
            return Result.Failure(IdentityErrors.SessionNotFound);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        string reason = string.IsNullOrWhiteSpace(request.Reason) ? "Revoked by user" : request.Reason.Trim();

        session.Revoke(now, reason);

        IReadOnlyList<RefreshTokenEntity> activeTokens = await _repository
            .GetActiveRefreshTokensByFamilyAsync(session.Id, cancellationToken)
            .ConfigureAwait(false);

        foreach (RefreshTokenEntity token in activeTokens)
        {
            token.Revoke(now, reason);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _sessionValidationService?.InvalidateSession(session.Id);
        return Result.Success();
    }
}
