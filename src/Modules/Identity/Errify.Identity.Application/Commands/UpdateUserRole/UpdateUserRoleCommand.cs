using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Queries.ListAdminUsers;
using Errify.Identity.Domain;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.UpdateUserRole;

public sealed record UpdateUserRoleCommand(
    Guid TargetUserId,
    string NewRole,
    Guid ActorUserId) : IRequest<Result<AdminUserDto>>;

public sealed class UpdateUserRoleCommandHandler
    : IRequestHandler<UpdateUserRoleCommand, Result<AdminUserDto>>
{
    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public UpdateUserRoleCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AdminUserDto>> HandleAsync(
        UpdateUserRoleCommand request,
        CancellationToken cancellationToken = default)
    {
        string normalizedRole = (request.NewRole ?? string.Empty).Trim();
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

        bool isDemotingFromAdmin = string.Equals(user.Role, UserRoles.Admin, StringComparison.Ordinal)
            && !string.Equals(normalizedRole, UserRoles.Admin, StringComparison.Ordinal);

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

        user.SetRole(normalizedRole);
        if (isDemotingFromAdmin)
        {
            await _repository.RevokeAllUserRefreshTokensAsync(
                    user.Id,
                    _timeProvider.GetUtcNow(),
                    "Account role demoted by admin",
                    cancellationToken)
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
