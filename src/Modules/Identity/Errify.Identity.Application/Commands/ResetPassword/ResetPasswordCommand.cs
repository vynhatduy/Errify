using Errify.Identity.Application.Abstractions;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.ResetPassword;

public sealed record ResetPasswordCommand(string Token, string NewPassword) : IRequest<Result>;

public sealed class ResetPasswordCommandHandler : IRequestHandler<ResetPasswordCommand, Result>
{
    private const int MinPasswordLength = 8;

    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITokenService _tokenService;
    private readonly IPasswordHasher _passwordHasher;
    private readonly TimeProvider _timeProvider;
    private readonly ISessionValidationService? _sessionValidationService;

    public ResetPasswordCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork,
        ITokenService tokenService,
        IPasswordHasher passwordHasher,
        TimeProvider timeProvider,
        ISessionValidationService? sessionValidationService = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _tokenService = tokenService;
        _passwordHasher = passwordHasher;
        _timeProvider = timeProvider;
        _sessionValidationService = sessionValidationService;
    }

    public async Task<Result> HandleAsync(
        ResetPasswordCommand request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return Result.Failure(IdentityErrors.InvalidPasswordResetToken);
        }

        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < MinPasswordLength)
        {
            return Result.Failure(IdentityErrors.InvalidPassword);
        }

        string tokenHash = _tokenService.HashToken(request.Token.Trim());
        PasswordResetToken? token = await _repository
            .FindPasswordResetTokenByHashAsync(tokenHash, cancellationToken)
            .ConfigureAwait(false);

        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (token is null || token.IsUsed || token.IsExpired(now))
        {
            return Result.Failure(IdentityErrors.InvalidPasswordResetToken);
        }

        User? user = await _repository.FindByIdAsync(token.UserId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure(IdentityErrors.InvalidPasswordResetToken);
        }

        string newHash = _passwordHasher.Hash(request.NewPassword);
        user.ChangePassword(newHash);
        user.RecordSuccessfulLogin();
        token.MarkUsed(now);

        await _repository.RevokeAllUserRefreshTokensAsync(
            user.Id,
            now,
            "Password reset",
            cancellationToken).ConfigureAwait(false);
        IReadOnlyList<Guid> revokedSessionIds = await _repository
            .RevokeAllUserSessionsAsync(user.Id, now, "Password reset", cancellationToken)
            .ConfigureAwait(false);

        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ConcurrencyConflictException)
        {
            return Result.Failure(IdentityErrors.ConcurrencyConflict);
        }

        _sessionValidationService?.InvalidateSessions(revokedSessionIds);
        return Result.Success();
    }
}
