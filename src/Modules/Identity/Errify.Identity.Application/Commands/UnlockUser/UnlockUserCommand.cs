using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Queries.ListAdminUsers;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.UnlockUser;

public sealed record UnlockUserCommand(Guid TargetUserId) : IRequest<Result<AdminUserDto>>;

public sealed class UnlockUserCommandHandler
    : IRequestHandler<UnlockUserCommand, Result<AdminUserDto>>
{
    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly TimeProvider _timeProvider;

    public UnlockUserCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _timeProvider = timeProvider;
    }

    public async Task<Result<AdminUserDto>> HandleAsync(
        UnlockUserCommand request,
        CancellationToken cancellationToken = default)
    {
        User? user = await _repository.FindByIdAsync(request.TargetUserId, cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure<AdminUserDto>(IdentityErrors.UserNotFound);
        }

        user.RecordSuccessfulLogin();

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
