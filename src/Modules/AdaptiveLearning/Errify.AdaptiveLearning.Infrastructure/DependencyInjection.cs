using Errify.AdaptiveLearning.Application.Abstractions;
using Errify.AdaptiveLearning.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Errify.AdaptiveLearning.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddAdaptiveLearningModule(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<AdaptiveLearningDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", AdaptiveLearningDbContext.Schema));

            IEnumerable<IInterceptor> interceptors = serviceProvider.GetServices<SaveChangesInterceptor>();
            options.AddInterceptors(interceptors);
        });

        services.AddScoped<IDailyReviewQueueRepository, DailyReviewQueueRepository>();
        services.AddScoped<IAdaptiveLearningUnitOfWork, AdaptiveLearningUnitOfWork>();

        return services;
    }
}
