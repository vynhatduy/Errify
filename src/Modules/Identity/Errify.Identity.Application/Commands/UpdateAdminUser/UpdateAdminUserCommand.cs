using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Queries.ListAdminUsers;
using Errify.Identity.Domain;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.UpdateAdminUser;

public sealed record UpdateAdminUserCommand(
    Guid TargetUserId,
    string Role,
    bool IsEmailVerified,
    string? LockAction,
    int? LockDurationMinutes,
    Guid ActorUserId) : IRequest<Result<AdminUserDto>>;

public sealed class UpdateAdminUserCommandHandler
    : IRequestHandler<UpdateAdminUserCommand, Result<AdminUserDto>>
{
    private const int MinLockMinutes = 5;
    private const int MaxLockMinutes = 365 * 24 * 60;

    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public UpdateAdminUserCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AdminUserDto>> HandleAsync(
        UpdateAdminUserCommand request,
        CancellationToken cancellationToken = default)
    {
        string normalizedRole = (request.Role ?? string.Empty).Trim();
        if (!UserRoles.IsValid(normalizedRole))
        {
            return Result.Failure<AdminUserDto>(IdentityErrors.InvalidRole);
        }

        User? user = await _repository.FindByIdAsync(request.TargetUserId, cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure<AdminUserDto>(IdentityErrors.UserNotFound);
        }

        bool isTargetAdmin = string.Equals(user.Role, UserRoles.Admin, StringComparison.Ordinal);
        bool isDemotingFromAdmin = isTargetAdmin && !string.Equals(normalizedRole, UserRoles.Admin, StringComparison.Ordinal);
        string lockAction = (request.LockAction ?? "keep").Trim().ToLowerInvariant();
        bool isLocking = lockAction == "lock";

        if (isDemotingFromAdmin)
        {
            if (user.Id == request.ActorUserId)
            {
                return Result.Failure<AdminUserDto>(IdentityErrors.CannotDemoteSelf);
            }

            int adminCount = await _repository.CountAdminsAsync(cancellationToken).ConfigureAwait(false);
            if (adminCount <= 1)
            {
                return Result.Failure<AdminUserDto>(IdentityErrors.CannotDemoteLastAdmin);
            }
        }

        if (isLocking)
        {
            if (user.Id == request.ActorUserId)
            {
                return Result.Failure<AdminUserDto>(IdentityErrors.CannotLockSelf);
            }

            if (isTargetAdmin && !isDemotingFromAdmin)
            {
                int adminCount = await _repository.CountAdminsAsync(cancellationToken).ConfigureAwait(false);
                if (adminCount <= 1)
                {
                    return Result.Failure<AdminUserDto>(IdentityErrors.CannotLockLastAdmin);
                }
            }

            int minutes = request.LockDurationMinutes ?? 1440;
            if (minutes is < MinLockMinutes or > MaxLockMinutes)
            {
                return Result.Failure<AdminUserDto>(IdentityErrors.InvalidLockDuration);
            }

            DateTimeOffset nowForLock = _timeProvider.GetUtcNow();
            user.LockOut(nowForLock.AddMinutes(minutes));
        }
        else if (lockAction == "unlock")
        {
            user.RecordSuccessfulLogin();
        }

        user.SetRole(normalizedRole);
        user.SetEmailVerified(request.IsEmailVerified);

        if (isLocking || isDemotingFromAdmin)
        {
            DateTimeOffset revokeNow = _timeProvider.GetUtcNow();
            string reason = isLocking ? "Account locked by admin" : "Account role changed by admin";
            await _repository.RevokeAllUserRefreshTokensAsync(user.Id, revokeNow, reason, cancellationToken)
                .ConfigureAwait(false);
        }

        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ConcurrencyConflictException)
        {
            return Result.Failure<AdminUserDto>(IdentityErrors.ConcurrencyConflict);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        return Result.Success(AdminUserDto.FromEntity(user, now));
    }
}
