using Errify.Gamification.Application.Abstractions;
using Errify.Gamification.Application.Services;
using Errify.Gamification.Contracts;
using Errify.Gamification.Infrastructure.Contracts;
using Errify.Gamification.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Errify.Gamification.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddGamificationModule(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<GamificationDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", GamificationDbContext.Schema));

            IEnumerable<IInterceptor> interceptors = serviceProvider.GetServices<SaveChangesInterceptor>();
            options.AddInterceptors(interceptors);
        });

        services.AddScoped<IGamificationProfileRepository, GamificationProfileRepository>();
        services.AddScoped<ICardRepository, CardRepository>();
        services.AddScoped<ICardAwardService, CardAwardService>();
        services.AddScoped<ICardAwardGateway, GamificationCardAwardGateway>();
        services.AddScoped<IGamificationXpGateway, GamificationXpGateway>();
        services.AddScoped<IGamificationUnitOfWork, GamificationUnitOfWork>();

        return services;
    }
}
