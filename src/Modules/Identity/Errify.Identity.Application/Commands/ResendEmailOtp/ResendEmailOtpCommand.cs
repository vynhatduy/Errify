using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Models;
using Errify.Identity.Application.Security;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.ResendEmailOtp;

public sealed record ResendEmailOtpCommand(string Email) : IRequest<Result>;

public sealed class ResendEmailOtpCommandHandler : IRequestHandler<ResendEmailOtpCommand, Result>
{
    private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan CooldownWindow = TimeSpan.FromSeconds(60);

    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITokenService _tokenService;
    private readonly IEmailVerificationNotifier _verificationNotifier;
    private readonly TimeProvider _timeProvider;
    private readonly IIdentitySettingsProvider? _settingsProvider;

    public ResendEmailOtpCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork,
        ITokenService tokenService,
        IEmailVerificationNotifier verificationNotifier,
        TimeProvider timeProvider,
        IIdentitySettingsProvider? settingsProvider = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _tokenService = tokenService;
        _verificationNotifier = verificationNotifier;
        _timeProvider = timeProvider;
        _settingsProvider = settingsProvider;
    }

    public async Task<Result> HandleAsync(
        ResendEmailOtpCommand request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            return Result.Failure(IdentityErrors.UserNotFound);
        }

        string normalizedEmail = request.Email.Trim().ToUpperInvariant();
        User? user = await _repository.FindByNormalizedEmailAsync(normalizedEmail, cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            return Result.Failure(IdentityErrors.UserNotFound);
        }

        if (user.IsEmailVerified)
        {
            return Result.Failure(IdentityErrors.EmailAlreadyVerified);
        }

        if (_settingsProvider is not null)
        {
            EffectiveIdentitySettings settings = await _settingsProvider
                .GetEffectiveSettingsAsync(cancellationToken)
                .ConfigureAwait(false);
            if (!settings.IsSmtpConfigured)
            {
                return Result.Failure(IdentityErrors.SmtpNotConfigured);
            }
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        DateTimeOffset? latestCreatedAt = await _repository
            .GetLatestVerificationTokenCreatedAtAsync(user.Id, cancellationToken)
            .ConfigureAwait(false);
        if (latestCreatedAt is not null && now - latestCreatedAt.Value < CooldownWindow)
        {
            return Result.Failure(IdentityErrors.OtpCooldownActive);
        }

        await _repository.InvalidateUnusedEmailVerificationTokensAsync(user.Id, now, cancellationToken)
            .ConfigureAwait(false);

        string otpCode = OtpCodeGenerator.GenerateNumericOtp();
        string otpHash = _tokenService.HashToken(otpCode);
        var token = new EmailVerificationToken(
            Guid.NewGuid(),
            user.Id,
            otpHash,
            now,
            now.Add(OtpLifetime));

        await _repository.AddEmailVerificationTokenAsync(token, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        await _verificationNotifier.NotifyAsync(user.Id, user.Email, otpCode, cancellationToken)
            .ConfigureAwait(false);

        return Result.Success();
    }
}
