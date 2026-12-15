using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Queries.ListAdminUsers;
using Errify.Identity.Domain;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.LockUser;

public sealed record LockUserCommand(
    Guid TargetUserId,
    int DurationMinutes,
    Guid ActorUserId) : IRequest<Result<AdminUserDto>>;

public sealed class LockUserCommandHandler
    : IRequestHandler<LockUserCommand, Result<AdminUserDto>>
{
    private const int MinLockMinutes = 5;
    private const int MaxLockMinutes = 365 * 24 * 60;

    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;
    private readonly ISessionValidationService? _sessionValidationService;

    public LockUserCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork,
        TimeProvider timeProvider,
        ISessionValidationService? sessionValidationService = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
        _sessionValidationService = sessionValidationService;
    }

    public async Task<Result<AdminUserDto>> HandleAsync(
        LockUserCommand request,
        CancellationToken cancellationToken = default)
    {
        if (request.DurationMinutes is < MinLockMinutes or > MaxLockMinutes)
        {
            return Result.Failure<AdminUserDto>(IdentityErrors.InvalidLockDuration);
        }

        User? user = await _repository.FindByIdAsync(request.TargetUserId, cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure<AdminUserDto>(IdentityErrors.UserNotFound);
        }

        if (user.Id == request.ActorUserId)
        {
            return Result.Failure<AdminUserDto>(IdentityErrors.CannotLockSelf);
        }

        if (string.Equals(user.Role, UserRoles.Admin, StringComparison.Ordinal))
        {
            int adminCount = await _repository.CountAdminsAsync(cancellationToken).ConfigureAwait(false);
            if (adminCount <= 1)
            {
                return Result.Failure<AdminUserDto>(IdentityErrors.CannotLockLastAdmin);
            }
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        user.LockOut(now.AddMinutes(request.DurationMinutes));
        await _repository.RevokeAllUserRefreshTokensAsync(user.Id, now, "Account locked by admin", cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<Guid> revokedSessionIds = await _repository
            .RevokeAllUserSessionsAsync(user.Id, now, "Account locked by admin", cancellationToken)
            .ConfigureAwait(false);

        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ConcurrencyConflictException)
        {
            return Result.Failure<AdminUserDto>(IdentityErrors.ConcurrencyConflict);
        }

        _sessionValidationService?.InvalidateSessions(revokedSessionIds);
        return Result.Success(AdminUserDto.FromEntity(user, now));
    }
}
