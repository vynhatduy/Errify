using Errify.UserProfile.Application.Abstractions;
using Errify.UserProfile.Contracts;
using Errify.UserProfile.Infrastructure.Contracts;
using Errify.UserProfile.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Errify.UserProfile.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddUserProfileModule(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<UserProfileDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", UserProfileDbContext.Schema));

            IEnumerable<IInterceptor> interceptors = serviceProvider.GetServices<SaveChangesInterceptor>();
            options.AddInterceptors(interceptors);
        });

        services.AddScoped<IUserProfileRepository, UserProfileRepository>();
        services.AddScoped<IDonationSettingsRepository, DonationSettingsRepository>();
        services.AddScoped<IDonationRecordRepository, DonationRecordRepository>();
        services.AddScoped<IUserFeedbackRepository, UserFeedbackRepository>();
        services.AddScoped<IUserProfileUnitOfWork, UserProfileUnitOfWork>();
        services.AddScoped<IUserProfileGateway, UserProfileGateway>();

        return services;
    }
}
