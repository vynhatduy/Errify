using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Queries.SearchUsersDirectory;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Queries.GetPublicUserIdentity;

public sealed record GetPublicUserIdentityQuery(
    Guid UserId,
    Guid? ViewerUserId = null,
    bool ViewerIsAdmin = false) : IRequest<Result<PublicUserIdentityDto>>;

public sealed record PublicUserIdentityDto(
    Guid UserId,
    string DisplayName,
    string EmailPreview,
    string Role,
    DateTimeOffset CreatedAtUtc,
    string? Bio = null);

public sealed class GetPublicUserIdentityQueryHandler
    : IRequestHandler<GetPublicUserIdentityQuery, Result<PublicUserIdentityDto>>
{
    private readonly IIdentityRepository _repository;

    public GetPublicUserIdentityQueryHandler(IIdentityRepository repository)
    {
        _repository = repository;
    }

    public async Task<Result<PublicUserIdentityDto>> HandleAsync(
        GetPublicUserIdentityQuery request,
        CancellationToken cancellationToken = default)
    {
        User? user = await _repository
            .FindByIdAsync(request.UserId, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return Result.Failure<PublicUserIdentityDto>(IdentityErrors.UserNotFound);
        }

        bool revealEmail = request.ViewerIsAdmin || (request.ViewerUserId.HasValue && request.ViewerUserId.Value == user.Id);
        return Result.Success(new PublicUserIdentityDto(
            user.Id,
            UserDirectoryFormatter.ResolveDisplayName(user.DisplayName, user.Email),
            UserDirectoryFormatter.FormatEmailPreview(user.Email, revealEmail),
            user.Role,
            user.CreatedAtUtc,
            user.Bio));
    }
}
