using Errify.Identity.Application.Abstractions;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.ChangeMyPassword;

public sealed record ChangeMyPasswordCommand(
    Guid UserId,
    string CurrentPassword,
    string NewPassword) : IRequest<Result>;

public sealed class ChangeMyPasswordCommandHandler
    : IRequestHandler<ChangeMyPasswordCommand, Result>
{
    private const int MinPasswordLength = 8;

    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly TimeProvider _timeProvider;
    private readonly ISessionValidationService? _sessionValidationService;

    public ChangeMyPasswordCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        TimeProvider? timeProvider = null,
        ISessionValidationService? sessionValidationService = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _sessionValidationService = sessionValidationService;
    }

    public async Task<Result> HandleAsync(
        ChangeMyPasswordCommand request,
        CancellationToken cancellationToken = default)
    {
        if (request.UserId == Guid.Empty)
        {
            return Result.Failure(IdentityErrors.UserNotFound);
        }

        if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < MinPasswordLength)
        {
            return Result.Failure(IdentityErrors.InvalidPassword);
        }

        User? user = await _repository.FindByIdAsync(request.UserId, cancellationToken).ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure(IdentityErrors.UserNotFound);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (user.IsLockedOut(now))
        {
            return Result.Failure(IdentityErrors.AccountLockedOut);
        }

        if (string.IsNullOrEmpty(request.CurrentPassword) ||
            !_passwordHasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            user.RecordFailedLogin(now);
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return Result.Failure(IdentityErrors.CurrentPasswordIncorrect);
        }

        if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
        {
            return Result.Failure(IdentityErrors.NewPasswordSameAsCurrent);
        }

        string newHash = _passwordHasher.Hash(request.NewPassword);
        user.RecordSuccessfulLogin();
        user.ChangePassword(newHash);
        await _repository.RevokeAllUserRefreshTokensAsync(user.Id, now, "Password changed", cancellationToken)
            .ConfigureAwait(false);
        IReadOnlyList<Guid> revokedSessionIds = await _repository
            .RevokeAllUserSessionsAsync(user.Id, now, "Password changed", cancellationToken)
            .ConfigureAwait(false);

        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        _sessionValidationService?.InvalidateSessions(revokedSessionIds);
        return Result.Success();
    }
}
