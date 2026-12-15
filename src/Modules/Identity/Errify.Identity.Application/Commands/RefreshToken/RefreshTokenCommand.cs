using Errify.Identity.Application.Abstractions;
using Errify.Identity.Domain;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.ClientMetadata;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using RefreshTokenEntity = Errify.Identity.Domain.Entities.RefreshToken;

namespace Errify.Identity.Application.Commands.RefreshToken;

public sealed record RefreshTokenCommand(
    string RefreshToken,
    string? IpAddress = null,
    string? UserAgent = null) : IRequest<Result<RefreshTokenResponse>>;

public sealed record RefreshTokenResponse(
    Guid UserId,
    string Email,
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    DateTimeOffset RefreshTokenExpiresAtUtc,
    string Role = UserRoles.Learner);

public sealed class RefreshTokenCommandHandler : IRequestHandler<RefreshTokenCommand, Result<RefreshTokenResponse>>
{
    private const string ReuseRevocationReason = "Refresh token reuse detected";
    private const string RotationRevocationReason = "Rotated";

    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITokenService _tokenService;
    private readonly TimeProvider _timeProvider;
    private readonly ISessionValidationService? _sessionValidationService;

    public RefreshTokenCommandHandler(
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

    public async Task<Result<RefreshTokenResponse>> HandleAsync(
        RefreshTokenCommand request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
        {
            return Result.Failure<RefreshTokenResponse>(IdentityErrors.InvalidRefreshToken);
        }

        string tokenHash = _tokenService.HashToken(request.RefreshToken.Trim());
        RefreshTokenEntity? existingToken = await _repository.FindRefreshTokenByHashAsync(tokenHash, cancellationToken)
            .ConfigureAwait(false);

        if (existingToken is null)
        {
            return Result.Failure<RefreshTokenResponse>(IdentityErrors.InvalidRefreshToken);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();

        try
        {
            if (existingToken.IsRevoked)
            {
                IReadOnlyList<RefreshTokenEntity> activeFamilyTokens = await _repository
                    .GetActiveRefreshTokensByFamilyAsync(existingToken.TokenFamilyId, cancellationToken)
                    .ConfigureAwait(false);

                foreach (RefreshTokenEntity familyToken in activeFamilyTokens)
                {
                    familyToken.Revoke(now, ReuseRevocationReason);
                }

                UserSession? compromisedSession = await _repository
                    .FindUserSessionByIdAsync(existingToken.TokenFamilyId, cancellationToken)
                    .ConfigureAwait(false);
                compromisedSession?.Revoke(now, ReuseRevocationReason);

                await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                _sessionValidationService?.InvalidateSession(existingToken.TokenFamilyId);
                return Result.Failure<RefreshTokenResponse>(IdentityErrors.RefreshTokenReused);
            }

            if (existingToken.IsExpired(now))
            {
                return Result.Failure<RefreshTokenResponse>(IdentityErrors.InvalidRefreshToken);
            }

            UserSession? session = await _repository
                .FindUserSessionByIdAsync(existingToken.TokenFamilyId, cancellationToken)
                .ConfigureAwait(false);
            if (session is not null && session.IsRevoked)
            {
                existingToken.Revoke(now, session.RevocationReason ?? "Session revoked");
                await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                _sessionValidationService?.InvalidateSession(existingToken.TokenFamilyId);
                return Result.Failure<RefreshTokenResponse>(IdentityErrors.InvalidRefreshToken);
            }

            User? user = await _repository.FindByIdAsync(existingToken.UserId, cancellationToken)
                .ConfigureAwait(false);
            if (user is null)
            {
                return Result.Failure<RefreshTokenResponse>(IdentityErrors.InvalidRefreshToken);
            }

            if (user.IsLockedOut(now))
            {
                return Result.Failure<RefreshTokenResponse>(IdentityErrors.AccountLockedOut);
            }

            string newAccessToken = _tokenService.GenerateAccessToken(user, existingToken.TokenFamilyId);
            string newRawRefreshToken = _tokenService.GenerateOpaqueToken();
            string newRefreshTokenHash = _tokenService.HashToken(newRawRefreshToken);

            DateTimeOffset accessTokenExpiresAt = now.Add(_tokenService.GetAccessTokenLifetime());
            DateTimeOffset refreshTokenExpiresAt = now.Add(_tokenService.GetRefreshTokenLifetime());

            if (session is not null)
            {
                ClientDeviceInfo device = ClientDeviceInfo.FromRequest(request.IpAddress, request.UserAgent);
                session.RecordActivity(
                    now,
                    refreshTokenExpiresAt,
                    device.IpAddress,
                    device.UserAgent,
                    device.Browser,
                    device.OperatingSystem,
                    device.DeviceType);
            }

            var newRefreshToken = new RefreshTokenEntity(
                Guid.NewGuid(),
                user.Id,
                existingToken.TokenFamilyId,
                newRefreshTokenHash,
                now,
                refreshTokenExpiresAt);

            existingToken.Revoke(now, RotationRevocationReason, newRefreshToken.Id);

            await _repository.AddRefreshTokenAsync(newRefreshToken, cancellationToken).ConfigureAwait(false);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return Result.Success(new RefreshTokenResponse(
                user.Id,
                user.Email,
                newAccessToken,
                newRawRefreshToken,
                accessTokenExpiresAt,
                refreshTokenExpiresAt,
                user.Role));
        }
        catch (ConcurrencyConflictException)
        {
            return Result.Failure<RefreshTokenResponse>(IdentityErrors.ConcurrencyConflict);
        }
    }
}
