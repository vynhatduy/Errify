using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Models;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.ForgotPassword;

public sealed record ForgotPasswordCommand(string Email, string ResetBaseUrl) : IRequest<Result>;

public sealed class ForgotPasswordCommandHandler : IRequestHandler<ForgotPasswordCommand, Result>
{
    public static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(5);
    public static readonly TimeSpan CooldownWindow = TimeSpan.FromSeconds(60);

    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly ITokenService _tokenService;
    private readonly IPasswordResetNotifier _passwordResetNotifier;
    private readonly TimeProvider _timeProvider;
    private readonly IIdentitySettingsProvider? _settingsProvider;

    public ForgotPasswordCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork,
        ITokenService tokenService,
        IPasswordResetNotifier passwordResetNotifier,
        TimeProvider timeProvider,
        IIdentitySettingsProvider? settingsProvider = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _tokenService = tokenService;
        _passwordResetNotifier = passwordResetNotifier;
        _timeProvider = timeProvider;
        _settingsProvider = settingsProvider;
    }

    public async Task<Result> HandleAsync(
        ForgotPasswordCommand request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email))
        {
            return Result.Success();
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

        string normalizedEmail = request.Email.Trim().ToUpperInvariant();
        User? user = await _repository.FindByNormalizedEmailAsync(normalizedEmail, cancellationToken)
            .ConfigureAwait(false);
        if (user is null)
        {
            // Anti-enumeration: do not reveal whether the email exists.
            return Result.Success();
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        DateTimeOffset? latestCreatedAt = await _repository
            .GetLatestPasswordResetTokenCreatedAtAsync(user.Id, cancellationToken)
            .ConfigureAwait(false);
        if (latestCreatedAt is not null && now - latestCreatedAt.Value < CooldownWindow)
        {
            return Result.Failure(IdentityErrors.PasswordResetCooldownActive);
        }

        await _repository.InvalidateUnusedPasswordResetTokensAsync(user.Id, now, cancellationToken)
            .ConfigureAwait(false);

        string rawToken = _tokenService.GenerateOpaqueToken();
        string tokenHash = _tokenService.HashToken(rawToken);
        var token = new PasswordResetToken(
            Guid.NewGuid(),
            user.Id,
            tokenHash,
            now,
            now.Add(TokenLifetime));

        await _repository.AddPasswordResetTokenAsync(token, cancellationToken).ConfigureAwait(false);
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        string baseUrl = string.IsNullOrWhiteSpace(request.ResetBaseUrl)
            ? string.Empty
            : request.ResetBaseUrl.TrimEnd('/');
        string resetUrl = $"{baseUrl}/reset-password?token={Uri.EscapeDataString(rawToken)}";

        await _passwordResetNotifier.NotifyAsync(user.Id, user.Email, resetUrl, cancellationToken)
            .ConfigureAwait(false);

        return Result.Success();
    }
}
