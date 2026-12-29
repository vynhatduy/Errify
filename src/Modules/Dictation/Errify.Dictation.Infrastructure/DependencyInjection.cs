using Errify.Dictation.Application.Abstractions;
using Errify.Dictation.Infrastructure.Persistence;
using Errify.Dictation.Infrastructure.Seed;
using Errify.Dictation.Infrastructure.Storage;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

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

        DictationStorageOptions storageSnapshot = BuildStorageOptions(configuration);
        if (storageSnapshot.R2.HasAnyValue && !storageSnapshot.R2.IsConfigured)
        {
            string missing = string.Join(", ", storageSnapshot.R2.GetMissingRequiredFields());
            throw new InvalidOperationException(
                $"Incomplete Cloudflare R2 storage configuration. Missing required settings: {missing}.");
        }

        services.Configure<DictationStorageOptions>(options =>
        {
            if (!string.IsNullOrWhiteSpace(storageSnapshot.RootPath))
            {
                options.RootPath = storageSnapshot.RootPath;
            }

            options.SeedZipPath = storageSnapshot.SeedZipPath;
            options.R2.AccountId = storageSnapshot.R2.AccountId;
            options.R2.AccessKeyId = storageSnapshot.R2.AccessKeyId;
            options.R2.SecretAccessKey = storageSnapshot.R2.SecretAccessKey;
            options.R2.BucketName = storageSnapshot.R2.BucketName;
            options.R2.PublicUrl = storageSnapshot.R2.PublicUrl;
            options.R2.KeyPrefix = storageSnapshot.R2.KeyPrefix;
            options.R2.ServiceUrl = storageSnapshot.R2.ServiceUrl;
        });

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

        if (storageSnapshot.UseR2)
        {
            services.AddSingleton<IDictationAudioStorage>(static sp =>
            {
                IOptions<DictationStorageOptions> options = sp.GetRequiredService<IOptions<DictationStorageOptions>>();
                return new R2DictationAudioStorage(
                    R2DictationAudioStorage.CreateS3Client(options.Value.R2),
                    options);
            });
        }
        else
        {
            services.AddSingleton<IDictationAudioStorage, LocalDictationAudioStorage>();
        }

        return services;
    }

    private static DictationStorageOptions BuildStorageOptions(IConfiguration? configuration)
    {
        var snapshot = new DictationStorageOptions();
        if (configuration is null)
        {
            return snapshot;
        }

        string? rootPath = configuration[$"{DictationStorageOptions.SectionName}:RootPath"];
        if (!string.IsNullOrWhiteSpace(rootPath))
        {
            snapshot.RootPath = rootPath;
        }

        snapshot.SeedZipPath = configuration[$"{DictationStorageOptions.SectionName}:SeedZipPath"];

        string r2Section = $"{DictationStorageOptions.SectionName}:R2";
        snapshot.R2.AccountId = FirstNonEmpty(
            configuration[$"{r2Section}:AccountId"],
            configuration["R2_ACCOUNT_ID"]);
        snapshot.R2.AccessKeyId = FirstNonEmpty(
            configuration[$"{r2Section}:AccessKeyId"],
            configuration["R2_ACCESS_KEY_ID"]);
        snapshot.R2.SecretAccessKey = FirstNonEmpty(
            configuration[$"{r2Section}:SecretAccessKey"],
            configuration["R2_SECRET_ACCESS_KEY"]);
        snapshot.R2.BucketName = FirstNonEmpty(
            configuration[$"{r2Section}:BucketName"],
            configuration["R2_BUCKET_NAME"]);
        snapshot.R2.PublicUrl = FirstNonEmptyNullable(
            configuration[$"{r2Section}:PublicUrl"],
            configuration["R2_PUBLIC_URL"]);
        snapshot.R2.KeyPrefix = FirstNonEmptyNullable(
            configuration[$"{r2Section}:KeyPrefix"],
            configuration["R2_KEY_PREFIX"]);
        snapshot.R2.ServiceUrl = FirstNonEmptyNullable(
            configuration[$"{r2Section}:ServiceUrl"],
            configuration["R2_SERVICE_URL"]);

        return snapshot;
    }

    private static string FirstNonEmpty(string? primary, string? fallback)
    {
        if (!string.IsNullOrWhiteSpace(primary))
        {
            return primary.Trim();
        }

        return !string.IsNullOrWhiteSpace(fallback) ? fallback.Trim() : string.Empty;
    }

    private static string? FirstNonEmptyNullable(string? primary, string? fallback)
    {
        string value = FirstNonEmpty(primary, fallback);
        return string.IsNullOrEmpty(value) ? null : value;
    }
}
