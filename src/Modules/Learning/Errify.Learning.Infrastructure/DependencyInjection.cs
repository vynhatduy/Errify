using Errify.Learning.Application.Abstractions;
using Errify.Learning.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Errify.Learning.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddLearningModule(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<LearningDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", LearningDbContext.Schema));

            IEnumerable<IInterceptor> interceptors = serviceProvider.GetServices<SaveChangesInterceptor>();
            options.AddInterceptors(interceptors);
        });

        services.AddScoped<ILearningSessionRepository, LearningSessionRepository>();
        services.AddScoped<IReflexSessionRepository, ReflexSessionRepository>();
        services.AddScoped<ILearningUnitOfWork, LearningUnitOfWork>();

        return services;
    }
}
