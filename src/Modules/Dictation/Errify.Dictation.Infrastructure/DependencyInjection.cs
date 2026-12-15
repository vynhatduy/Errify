using Errify.Dictation.Application.Abstractions;
using Errify.Dictation.Infrastructure.Persistence;
using Errify.Dictation.Infrastructure.Seed;
using Errify.Dictation.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Errify.Dictation.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddDictationModule(
        this IServiceCollection services,
        string connectionString,
        IConfiguration? configuration = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        if (configuration is not null)
        {
            string? rootPath = configuration[$"{DictationStorageOptions.SectionName}:RootPath"];
            string? seedZipPath = configuration[$"{DictationStorageOptions.SectionName}:SeedZipPath"];
            services.Configure<DictationStorageOptions>(options =>
            {
                if (!string.IsNullOrWhiteSpace(rootPath))
                {
                    options.RootPath = rootPath;
                }

                if (!string.IsNullOrWhiteSpace(seedZipPath))
                {
                    options.SeedZipPath = seedZipPath;
                }
            });
        }
        else
        {
            services.AddOptions<DictationStorageOptions>();
        }

        services.AddDbContext<DictationDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", DictationDbContext.Schema));

            IEnumerable<IInterceptor> interceptors = serviceProvider.GetServices<SaveChangesInterceptor>();
            options.AddInterceptors(interceptors);
        });

        services.AddScoped<IDictationRepository, DictationRepository>();
        services.AddScoped<IDictationUnitOfWork, DictationUnitOfWork>();
        services.AddScoped<DictationStartupSeeder>();
        services.AddSingleton<IDictationAudioStorage, LocalDictationAudioStorage>();

        return services;
    }
}
