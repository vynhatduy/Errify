using Errify.Identity.Application.Abstractions;
using Errify.Identity.Infrastructure.Notifications;
using Errify.Identity.Infrastructure.Persistence;
using Errify.Identity.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Errify.Identity.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddIdentityModule(
        this IServiceCollection services,
        IConfiguration configuration,
        string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        IConfigurationSection jwtSection = configuration.GetSection(JwtOptions.SectionName);
        services.Configure<JwtOptions>(options =>
        {
            if (jwtSection["Issuer"] is { Length: > 0 } issuer)
            {
                options.Issuer = issuer;
            }

            if (jwtSection["Audience"] is { Length: > 0 } audience)
            {
                options.Audience = audience;
            }

            if (jwtSection["SigningKey"] is { Length: > 0 } signingKey)
            {
                options.SigningKey = signingKey;
            }

            if (int.TryParse(jwtSection["AccessTokenMinutes"], out int accessMinutes) && accessMinutes > 0)
            {
                options.AccessTokenMinutes = accessMinutes;
            }

            if (int.TryParse(jwtSection["RefreshTokenDays"], out int refreshDays) && refreshDays > 0)
            {
                options.RefreshTokenDays = refreshDays;
            }
        });

        services.Configure<AdminBootstrapOptions>(adminOptions =>
        {
            IConfigurationSection adminSection = configuration.GetSection(AdminBootstrapOptions.SectionName);
            if (adminSection["Email"] is { Length: > 0 } adminEmail)
            {
                adminOptions.Email = adminEmail;
            }

            if (adminSection["Password"] is { Length: > 0 } adminPassword)
            {
                adminOptions.Password = adminPassword;
            }

            if (bool.TryParse(adminSection["AutoPromoteFirstUser"], out bool autoPromote))
            {
                adminOptions.AutoPromoteFirstUser = autoPromote;
            }
        });

        services.AddSingleton<IAdminBootstrapSettings, AdminBootstrapSettingsAdapter>();
        services.AddScoped<AdminBootstrapSeeder>();
        services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        services.AddSingleton<ITokenService, JwtTokenService>();
        services.TryAddScoped<IEmailVerificationNotifier, NoOpEmailVerificationNotifier>();

        services.AddDbContext<IdentityDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", IdentityDbContext.Schema));

            IEnumerable<IInterceptor> interceptors = serviceProvider.GetServices<SaveChangesInterceptor>();
            options.AddInterceptors(interceptors);
        });

        services.AddScoped<IIdentityRepository, IdentityRepository>();
        services.AddScoped<IIdentityUnitOfWork, IdentityUnitOfWork>();

        return services;
    }
}
