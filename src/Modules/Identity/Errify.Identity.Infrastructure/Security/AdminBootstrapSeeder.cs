using Errify.Identity.Application.Abstractions;
using Errify.Identity.Contracts;
using Errify.Identity.Domain;
using Errify.Identity.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Errify.Identity.Infrastructure.Security;

public sealed class AdminBootstrapSeeder
{
    private readonly IIdentityRepository _repository;
    private readonly IIdentityUnitOfWork _unitOfWork;
    private readonly IPasswordHasher _passwordHasher;
    private readonly TimeProvider _timeProvider;
    private readonly AdminBootstrapOptions _options;
    private readonly ILogger<AdminBootstrapSeeder> _logger;

    public AdminBootstrapSeeder(
        IIdentityRepository repository,
        IIdentityUnitOfWork unitOfWork,
        IPasswordHasher passwordHasher,
        TimeProvider timeProvider,
        IOptions<AdminBootstrapOptions> options,
        ILogger<AdminBootstrapSeeder> logger)
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _passwordHasher = passwordHasher;
        _timeProvider = timeProvider;
        _options = options.Value;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        string email = (_options.Email ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        string normalizedEmail = email.ToUpperInvariant();
        User? existing = await _repository.FindByNormalizedEmailAsync(normalizedEmail, cancellationToken)
            .ConfigureAwait(false);

        if (existing is not null)
        {
            if (!string.Equals(existing.Role, UserRoles.Admin, StringComparison.Ordinal))
            {
                existing.PromoteToAdmin();
                await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
                _logger.LogInformation("Promoted configured bootstrap user {Email} to Admin.", email);
            }

            return;
        }

        if (string.IsNullOrWhiteSpace(_options.Password) || _options.Password.Length < 8)
        {
            _logger.LogWarning(
                "AdminBootstrap:Email is set for {Email}, but AdminBootstrap:Password is missing or shorter than 8 characters; skipping creation.",
                email);
            return;
        }

        DateTimeOffset now = _timeProvider.GetUtcNow();
        string passwordHash = _passwordHasher.Hash(_options.Password);
        var adminUser = User.Register(Guid.NewGuid(), email, passwordHash, now, UserRoles.Admin);
        adminUser.VerifyEmail();

        await _repository.AddUserAsync(adminUser, cancellationToken).ConfigureAwait(false);
        _unitOfWork.EnqueueIntegrationEvent(new UserRegisteredIntegrationEvent(Guid.NewGuid(), adminUser.Id, now));
        await _unitOfWork.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        _logger.LogInformation("Created bootstrap Admin account for {Email}.", email);
    }
}
