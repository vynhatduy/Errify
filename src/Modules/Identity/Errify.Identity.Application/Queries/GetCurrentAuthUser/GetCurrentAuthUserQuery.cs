using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Queries.SearchUsersDirectory;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Queries.GetCurrentAuthUser;

public sealed record GetCurrentAuthUserQuery(Guid UserId) : IRequest<Result<CurrentAuthUserResponse>>;

public sealed record CurrentAuthUserResponse(
    Guid UserId,
    string Email,
    string Role,
    string DisplayName = "",
    string? Bio = null,
    string? PhoneNumber = null,
    bool IsEmailVerified = false,
    DateTimeOffset CreatedAtUtc = default);

public sealed class GetCurrentAuthUserQueryHandler
    : IRequestHandler<GetCurrentAuthUserQuery, Result<CurrentAuthUserResponse>>
{
    private readonly IIdentityRepository _repository;

    public GetCurrentAuthUserQueryHandler(IIdentityRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<CurrentAuthUserResponse>> HandleAsync(
        GetCurrentAuthUserQuery request,
        CancellationToken cancellationToken = default)
    {
        if (request.UserId == Guid.Empty)
        {
            return Result.Failure<CurrentAuthUserResponse>(IdentityErrors.UserNotFound);
        }

        User? user = await _repository.FindByIdAsync(request.UserId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure<CurrentAuthUserResponse>(IdentityErrors.UserNotFound);
        }

        return Result.Success(new CurrentAuthUserResponse(
            user.Id,
            user.Email,
            user.Role,
            UserDirectoryFormatter.ResolveDisplayName(user.DisplayName, user.Email),
            user.Bio,
            user.PhoneNumber,
            user.IsEmailVerified,
            user.CreatedAtUtc));
    }
}
