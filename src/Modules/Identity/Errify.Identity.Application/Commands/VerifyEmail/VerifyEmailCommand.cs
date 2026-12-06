using Errify.Identity.Application.Abstractions;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.VerifyEmail;

public sealed record VerifyEmailCommand(string Email, string Token) : IRequest<Result>;

public sealed class VerifyEmailCommandHandler : IRequestHandler<VerifyEmailCommand, Result>
{
    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITokenService _tokenService;
    private readonly TimeProvider _timeProvider;

    public VerifyEmailCommandHandler(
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

    public async Task<Result> HandleAsync(VerifyEmailCommand request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Token))
        {
            return Result.Failure(IdentityErrors.InvalidVerificationToken);
        }

        string normalizedEmail = request.Email.Trim().ToUpperInvariant();
        User? user = await _repository.FindByNormalizedEmailAsync(normalizedEmail, cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure(IdentityErrors.InvalidVerificationToken);
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (user.IsLockedOut(now))
        {
            return Result.Failure(IdentityErrors.AccountLockedOut);
        }

        string tokenHash = _tokenService.HashToken(request.Token.Trim());
        EmailVerificationToken? token = await _repository
            .FindEmailVerificationTokenAsync(user.Id, tokenHash, cancellationToken)
            .ConfigureAwait(false);

        if (token is null || token.IsUsed || token.IsExpired(now))
        {
            user.RecordFailedLogin(now);
            if (user.IsLockedOut(now))
            {
                await _repository.InvalidateUnusedEmailVerificationTokensAsync(user.Id, now, cancellationToken)
                    .ConfigureAwait(false);
            }

            try
            {
                await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (ConcurrencyConflictException)
            {
                // Ignore concurrent lockout counter race on failed OTP attempts.
            }

            return Result.Failure(IdentityErrors.InvalidVerificationToken);
        }

        user.RecordSuccessfulLogin();
        user.VerifyEmail();
        token.MarkUsed(now);

        try
        {
            await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (ConcurrencyConflictException)
        {
            return Result.Failure(IdentityErrors.ConcurrencyConflict);
        }

        return Result.Success();
    }
}
