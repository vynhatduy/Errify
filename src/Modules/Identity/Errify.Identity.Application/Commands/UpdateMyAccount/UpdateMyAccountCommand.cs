using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Queries.SearchUsersDirectory;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.UpdateMyAccount;

public sealed record UpdateMyAccountCommand(
    Guid UserId,
    string? DisplayName,
    string? Bio,
    string? PhoneNumber) : IRequest<Result<UserAccountInfoDto>>;

public sealed record UserAccountInfoDto(
    Guid UserId,
    string Email,
    string DisplayName,
    string? Bio,
    string? PhoneNumber,
    string Role,
    bool IsEmailVerified,
    DateTimeOffset CreatedAtUtc);

public sealed class UpdateMyAccountCommandHandler
    : IRequestHandler<UpdateMyAccountCommand, Result<UserAccountInfoDto>>
{
    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;

    public UpdateMyAccountCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
    }

    public async Task<Result<UserAccountInfoDto>> HandleAsync(
        UpdateMyAccountCommand request,
        CancellationToken cancellationToken = default)
    {
        if (request.UserId == Guid.Empty)
        {
            return Result.Failure<UserAccountInfoDto>(IdentityErrors.UserNotFound);
        }

        User? user = await _repository.FindByIdAsync(request.UserId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure<UserAccountInfoDto>(IdentityErrors.UserNotFound);
        }

        try
        {
            user.UpdatePersonalInfo(request.DisplayName, request.Bio, request.PhoneNumber);
        }
        catch (DomainException ex)
        {
            return Result.Failure<UserAccountInfoDto>(ex.Error);
        }

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return Result.Success(new UserAccountInfoDto(
            user.Id,
            user.Email,
            UserDirectoryFormatter.ResolveDisplayName(user.DisplayName, user.Email),
            user.Bio,
            user.PhoneNumber,
            user.Role,
            user.IsEmailVerified,
            user.CreatedAtUtc));
    }
}
