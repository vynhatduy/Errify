using Errify.ErrorAnalysis.Application.Abstractions;
using Errify.ErrorAnalysis.Contracts;
using Errify.ErrorAnalysis.Infrastructure.Contracts;
using Errify.ErrorAnalysis.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Errify.ErrorAnalysis.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddErrorAnalysisModule(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<ErrorAnalysisDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", ErrorAnalysisDbContext.Schema));

            IEnumerable<IInterceptor> interceptors = serviceProvider.GetServices<SaveChangesInterceptor>();
            options.AddInterceptors(interceptors);
        });

        services.AddScoped<IUserErrorRecordRepository, UserErrorRecordRepository>();
        services.AddScoped<IErrorAnalysisUnitOfWork, ErrorAnalysisUnitOfWork>();
        services.AddScoped<IErrorAnalysisGateway, ErrorAnalysisGateway>();

        return services;
    }
}
