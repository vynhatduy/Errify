using Errify.Identity.Application.Abstractions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using RefreshTokenEntity = Errify.Identity.Domain.Entities.RefreshToken;

namespace Errify.Identity.Application.Commands.Logout;

public sealed record LogoutCommand(string? RefreshToken) : IRequest<Result>;

public sealed class LogoutCommandHandler : IRequestHandler<LogoutCommand, Result>
{
    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITokenService _tokenService;
    private readonly TimeProvider _timeProvider;

    public LogoutCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork,
        ITokenService tokenService,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _tokenService = tokenService;
        _timeProvider = timeProvider;
    }

    public async Task<Result> HandleAsync(LogoutCommand request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return Result.Success();
        }

        string tokenHash = _tokenService.HashToken(request.RefreshToken.Trim());
        RefreshTokenEntity? existingToken = await _repository.FindRefreshTokenByHashAsync(tokenHash, cancellationToken)
            .ConfigureAwait(false);

        if (existingToken is not null && !existingToken.IsRevoked)
        {
            existingToken.Revoke(_timeProvider.GetUtcNow(), "LoggedOut");
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return Result.Success();
    }
}
