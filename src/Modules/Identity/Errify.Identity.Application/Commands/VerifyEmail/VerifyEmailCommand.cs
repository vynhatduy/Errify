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

        string tokenHash = _tokenService.HashToken(request.Token.Trim());
        EmailVerificationToken? token = await _repository
            .FindEmailVerificationTokenAsync(user.Id, tokenHash, cancellationToken)
            .ConfigureAwait(false);

        DateTimeOffset now = _timeProvider.GetUtcNow();
        if (token is null || token.IsUsed || token.IsExpired(now))
        {
            return Result.Failure(IdentityErrors.InvalidVerificationToken);
        }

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
