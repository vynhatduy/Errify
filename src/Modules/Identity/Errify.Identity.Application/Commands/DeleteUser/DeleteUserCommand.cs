using Errify.Identity.Application.Abstractions;
using Errify.Identity.Domain;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.DeleteUser;

public sealed record DeleteUserCommand(
    Guid TargetUserId,
    Guid ActorUserId) : IRequest<Result>;

public sealed class DeleteUserCommandHandler
    : IRequestHandler<DeleteUserCommand, Result>
{
    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public DeleteUserCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result> HandleAsync(
        DeleteUserCommand request,
        CancellationToken cancellationToken = default)
    {
        User? user = await _repository.FindByIdAsync(request.TargetUserId, cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure(IdentityErrors.UserNotFound);
        }

        if (user.Id == request.ActorUserId)
        {
            return Result.Failure(IdentityErrors.CannotDeleteSelf);
        }

        if (string.Equals(user.Role, UserRoles.Admin, StringComparison.Ordinal))
        {
            int adminCount = await _repository.CountAdminsAsync(cancellationToken).ConfigureAwait(false);
            if (adminCount <= 1)
            {
                return Result.Failure(IdentityErrors.CannotDeleteLastAdmin);
            }
        }

        _repository.RemoveUser(user);

        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ConcurrencyConflictException)
        {
            return Result.Failure(IdentityErrors.ConcurrencyConflict);
        }

        return Result.Success();
    }
}
