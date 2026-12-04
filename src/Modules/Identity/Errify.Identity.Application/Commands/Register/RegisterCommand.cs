using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Models;
using Errify.Identity.Application.Security;
using Errify.Identity.Contracts;
using Errify.Identity.Domain;
using Errify.Identity.Domain.Entities;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;

namespace Errify.Identity.Application.Commands.Register;

public sealed record RegisterCommand(string Email, string Password) : IRequest<Result<RegisterResponse>>;

public sealed record RegisterResponse(
    Guid UserId,
    string Email,
    bool RequiresEmailVerification = false);

public sealed class RegisterCommandHandler : IRequestHandler<RegisterCommand, Result<RegisterResponse>>
{
    private static readonly TimeSpan VerificationTokenLifetime = TimeSpan.FromMinutes(15);

    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly ITokenService _tokenService;
    private readonly IEmailVerificationNotifier _verificationNotifier;
    private readonly TimeProvider _timeProvider;
    private readonly IAdminBootstrapSettings? _bootstrapSettings;
    private readonly IIdentitySettingsProvider? _settingsProvider;

    public RegisterCommandHandler(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        ITokenService tokenService,
        IEmailVerificationNotifier verificationNotifier,
        TimeProvider timeProvider,
        IAdminBootstrapSettings? bootstrapSettings = null,
        IIdentitySettingsProvider? settingsProvider = null)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _tokenService = tokenService;
        _verificationNotifier = verificationNotifier;
        _timeProvider = timeProvider;
        _bootstrapSettings = bootstrapSettings;
        _settingsProvider = settingsProvider;
    }

    public async Task<Result<RegisterResponse>> HandleAsync(
        RegisterCommand request,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Password) || request.Password.Length < 8)
        {
            return Result.Failure<RegisterResponse>(IdentityErrors.InvalidPassword);
        }

        string normalizedEmail = (request.Email ?? string.Empty).Trim().ToUpperInvariant();
        if (await _repository.ExistsByNormalizedEmailAsync(normalizedEmail, cancellationToken).ConfigureAwait(false))
        {
            return Result.Failure<RegisterResponse>(IdentityErrors.EmailAlreadyExists);
        }

        string assignedRole = UserRoles.Learner;
        if (_bootstrapSettings?.AutoPromoteFirstUser == true &&
            !await _repository.AnyAdminExistsAsync(cancellationToken).ConfigureAwait(false))
        {
            assignedRole = UserRoles.Admin;
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        string passwordHash = _passwordHasher.Hash(request.Password);
        var user = User.Register(Guid.NewGuid(), request.Email ?? string.Empty, passwordHash, now, assignedRole);

        bool requireEmailVerification = false;
        if (_settingsProvider is not null)
        {
            EffectiveIdentitySettings effectiveSettings = await _settingsProvider
                .GetEffectiveSettingsAsync(cancellationToken)
                .ConfigureAwait(false);
            requireEmailVerification = effectiveSettings.RequireEmailVerification;
        }

        string rawVerificationToken = requireEmailVerification
            ? OtpCodeGenerator.GenerateNumericOtp()
            : _tokenService.GenerateOpaqueToken();
        string verificationTokenHash = _tokenService.HashToken(rawVerificationToken);
        var verificationToken = new EmailVerificationToken(
            Guid.NewGuid(),
            user.Id,
            verificationTokenHash,
            now,
            now.Add(VerificationTokenLifetime));

        await _repository.AddUserAsync(user, cancellationToken).ConfigureAwait(false);
        await _repository.AddEmailVerificationTokenAsync(verificationToken, cancellationToken).ConfigureAwait(false);
        _unitOfWork.EnqueueIntegrationEvent(new UserRegisteredIntegrationEvent(Guid.NewGuid(), user.Id, now));
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (_settingsProvider is null || requireEmailVerification)
        {
            await _verificationNotifier.NotifyAsync(user.Id, user.Email, rawVerificationToken, cancellationToken)
                .ConfigureAwait(false);
        }

        return Result.Success(new RegisterResponse(user.Id, user.Email, requireEmailVerification));
    }
}
