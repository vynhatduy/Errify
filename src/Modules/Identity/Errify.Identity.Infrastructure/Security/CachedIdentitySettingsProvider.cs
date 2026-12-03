using Errify.Identity.Application.Abstractions;
using Errify.Identity.Application.Models;
using Errify.Identity.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Errify.Identity.Infrastructure.Security;

internal sealed class CachedIdentitySettingsProvider : IIdentitySettingsProvider, IDisposable
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptionsMonitor<EmailOptions> _emailOptions;
    private readonly IIdentitySecretProtector _secretProtector;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private EffectiveIdentitySettings? _cached;

    public CachedIdentitySettingsProvider(
        IServiceScopeFactory scopeFactory,
        IOptionsMonitor<EmailOptions> emailOptions,
        IIdentitySecretProtector secretProtector)
    {
        _scopeFactory = scopeFactory;
        _emailOptions = emailOptions;
        _secretProtector = secretProtector;
    }

    public async Task<EffectiveIdentitySettings> GetEffectiveSettingsAsync(CancellationToken cancellationToken = default)
    {
        EffectiveIdentitySettings? cached = Volatile.Read(ref _cached);
        if (cached is not null)
        {
            return cached;
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            cached = _cached;
            if (cached is not null)
            {
                return cached;
            }

            EffectiveIdentitySettings fallback = GetEnvironmentFallback();
            try
            {
                await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
                IIdentityRepository? repository = scope.ServiceProvider.GetService<IIdentityRepository>();
                if (repository is not null)
                {
                    IdentityAuthSettings? stored = await repository
                        .GetAuthSettingsAsync(cancellationToken)
                        .ConfigureAwait(false);

                    if (stored is not null)
                    {
                        string password = string.IsNullOrWhiteSpace(stored.SmtpPasswordEncrypted)
                            ? fallback.SmtpPassword
                            : _secretProtector.Unprotect(stored.SmtpPasswordEncrypted);

                        EffectiveIdentitySettings fromDb = new(
                            stored.RequireEmailVerification,
                            string.IsNullOrWhiteSpace(stored.SmtpHost) ? fallback.SmtpHost : stored.SmtpHost,
                            stored.SmtpPort > 0 ? stored.SmtpPort : fallback.SmtpPort,
                            stored.SmtpUseSsl,
                            string.IsNullOrWhiteSpace(stored.SmtpUsername) ? fallback.SmtpUsername : stored.SmtpUsername,
                            password,
                            string.IsNullOrWhiteSpace(stored.SmtpFromEmail) ? fallback.SmtpFromEmail : stored.SmtpFromEmail,
                            string.IsNullOrWhiteSpace(stored.SmtpFromName) ? fallback.SmtpFromName : stored.SmtpFromName);

                        Volatile.Write(ref _cached, fromDb);
                        return fromDb;
                    }
                }
            }
            catch
            {
                // Fall back to environment options if database settings table is not yet migrated.
            }

            Volatile.Write(ref _cached, fallback);
            return fallback;
        }
        finally
        {
            _gate.Release();
        }
    }

    public void Invalidate()
    {
        Volatile.Write(ref _cached, null);
    }

    private EffectiveIdentitySettings GetEnvironmentFallback()
    {
        EmailOptions opts = _emailOptions.CurrentValue;
        return new EffectiveIdentitySettings(
            opts.RequireEmailVerification,
            (opts.SmtpHost ?? string.Empty).Trim(),
            opts.SmtpPort is > 0 and <= 65535 ? opts.SmtpPort : 587,
            opts.SmtpUseSsl,
            (opts.SmtpUsername ?? string.Empty).Trim(),
            (opts.SmtpPassword ?? string.Empty).Trim(),
            (opts.SmtpFromEmail ?? string.Empty).Trim(),
            string.IsNullOrWhiteSpace(opts.SmtpFromName) ? "Errify" : opts.SmtpFromName.Trim());
    }

    public void Dispose()
    {
        _gate.Dispose();
    }
}
