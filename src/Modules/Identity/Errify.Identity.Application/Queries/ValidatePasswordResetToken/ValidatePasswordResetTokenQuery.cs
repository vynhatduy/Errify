using Errify.Identity.Application.Abstractions;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Queries.ValidatePasswordResetToken;

public sealed record ValidatePasswordResetTokenQuery(string Token) : IRequest<Result>;

public sealed class ValidatePasswordResetTokenQueryHandler
    : IRequestHandler<ValidatePasswordResetTokenQuery, Result>
{
    private readonly IIdentityRepository _repository;
    private readonly ITokenService _tokenService;
    private readonly TimeProvider _timeProvider;

    public ValidatePasswordResetTokenQueryHandler(
        IIdentityRepository repository,
        ITokenService tokenService,
        TimeProvider timeProvider)
    {
        _repository = repository;
        _tokenService = tokenService;
        _timeProvider = timeProvider;
    }

    public async Task<Result> HandleAsync(
        ValidatePasswordResetTokenQuery request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return Result.Failure(IdentityErrors.InvalidPasswordResetToken);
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

        return Result.Success();
    }
}
