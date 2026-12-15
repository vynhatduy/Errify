using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Models;
using Errify.Identity.Domain;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.ClientMetadata;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using RefreshTokenEntity = Errify.Identity.Domain.Entities.RefreshToken;

namespace Errify.Identity.Application.Commands.Login;

public sealed record LoginCommand(
    string Email,
    string Password,
    string? IpAddress = null,
    string? UserAgent = null) : IRequest<Result<LoginResponse>>;

public sealed record LoginResponse(
    Guid UserId,
    string Email,
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAtUtc,
    DateTimeOffset RefreshTokenExpiresAtUtc,
    string Role = UserRoles.Learner,
    bool IsEmailVerified = false,
    bool RequiresEmailVerification = false,
    Guid SessionId = default);

public sealed class LoginCommandHandler : IRequestHandler<LoginCommand, Result<LoginResponse>>
{
    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly TimeProvider _timeProvider;
    private readonly IIdentitySettingsProvider? _settingsProvider;

    public LoginCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        ITokenService tokenService,
        TimeProvider timeProvider,
        IIdentitySettingsProvider? settingsProvider = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _timeProvider = timeProvider;
        _settingsProvider = settingsProvider;
    }

    public async Task<Result<LoginResponse>> HandleAsync(
        LoginCommand request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return Result.Failure<LoginResponse>(IdentityErrors.InvalidCredentials);
        }

        string normalizedEmail = request.Email.Trim().ToUpperInvariant();
        User? user = await _repository.FindByNormalizedEmailAsync(normalizedEmail, cancellationToken)
            .ConfigureAwait(false);

        if (user is null)
        {
            return Result.Failure<LoginResponse>(IdentityErrors.InvalidCredentials);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (user.IsLockedOut(now))
        {
            return Result.Failure<LoginResponse>(IdentityErrors.AccountLockedOut);
        }

        if (!_passwordHasher.Verify(request.Password, user.PasswordHash))
        {
            user.RecordFailedLogin(now);
            try
            {
                await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (ConcurrencyConflictException)
            {
                return Result.Failure<LoginResponse>(IdentityErrors.ConcurrencyConflict);
            }

            return Result.Failure<LoginResponse>(IdentityErrors.InvalidCredentials);
        }

        user.RecordSuccessfulLogin();

        Guid sessionId = Guid.NewGuid();
        string accessToken = _tokenService.GenerateAccessToken(user, sessionId);
        string rawRefreshToken = _tokenService.GenerateOpaqueToken();
        string refreshTokenHash = _tokenService.HashToken(rawRefreshToken);

        DateTimeOffset accessTokenExpiresAt = now.Add(_tokenService.GetAccessTokenLifetime());
        DateTimeOffset refreshTokenExpiresAt = now.Add(_tokenService.GetRefreshTokenLifetime());

        ClientDeviceInfo device = ClientDeviceInfo.FromRequest(request.IpAddress, request.UserAgent);
        var userSession = new UserSession(
            sessionId,
            user.Id,
            now,
            refreshTokenExpiresAt,
            device.IpAddress,
            device.UserAgent,
            device.Browser,
            device.OperatingSystem,
            device.DeviceType);

        var refreshToken = new RefreshTokenEntity(
            Guid.NewGuid(),
            user.Id,
            sessionId,
            refreshTokenHash,
            now,
            refreshTokenExpiresAt);

        await _repository.AddUserSessionAsync(userSession, cancellationToken).ConfigureAwait(false);
        await _repository.AddRefreshTokenAsync(refreshToken, cancellationToken).ConfigureAwait(false);

        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ConcurrencyConflictException)
        {
            return Result.Failure<LoginResponse>(IdentityErrors.ConcurrencyConflict);
        }

        bool requiresEmailVerification = false;
        if (_settingsProvider is not null)
        {
            EffectiveIdentitySettings settings = await _settingsProvider
                .GetEffectiveSettingsAsync(cancellationToken)
                .ConfigureAwait(false);
            requiresEmailVerification = settings.RequireEmailVerification;
        }

        return Result.Success(new LoginResponse(
            user.Id,
            user.Email,
            accessToken,
            rawRefreshToken,
            accessTokenExpiresAt,
            refreshTokenExpiresAt,
            user.Role,
            user.IsEmailVerified,
            requiresEmailVerification,
            sessionId));
    }
}
