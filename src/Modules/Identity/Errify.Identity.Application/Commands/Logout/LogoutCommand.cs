using Errify.Identity.Application.Abstractions;
using Errify.Identity.Domain.Entities;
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
    private readonly ISessionValidationService? _sessionValidationService;

    public LogoutCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork,
        ITokenService tokenService,
        TimeProvider timeProvider,
        ISessionValidationService? sessionValidationService = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _tokenService = tokenService;
        _timeProvider = timeProvider;
        _sessionValidationService = sessionValidationService;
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

        if (existingToken is not null)
        {
            DateTimeOffset now = _timeProvider.GetUtcNow();
            bool modified = false;

            if (!existingToken.IsRevoked)
            {
                existingToken.Revoke(now, "LoggedOut");
                modified = true;
            }

            UserSession? session = await _repository
                .FindUserSessionByIdAsync(existingToken.TokenFamilyId, cancellationToken)
                .ConfigureAwait(false);
            if (session is not null && !session.IsRevoked)
            {
                session.Revoke(now, "LoggedOut");
                modified = true;
            }

            if (modified)
            {
                await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }

            _sessionValidationService?.InvalidateSession(existingToken.TokenFamilyId);
        }

        return Result.Success();
    }
}
