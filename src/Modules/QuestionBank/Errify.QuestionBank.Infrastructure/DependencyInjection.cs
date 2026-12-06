using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Contracts;
using Errify.QuestionBank.Infrastructure.AI;
using Errify.QuestionBank.Infrastructure.Contracts;
using Errify.QuestionBank.Infrastructure.Persistence;
using Errify.QuestionBank.Infrastructure.Seed;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Errify.QuestionBank.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddQuestionBankModule(
        this IServiceCollection services,
        string connectionString,
        bool useRealAi = false)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<QuestionBankDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", QuestionBankDbContext.Schema));

            IEnumerable<IInterceptor> interceptors = serviceProvider.GetServices<SaveChangesInterceptor>();
            options.AddInterceptors(interceptors);
        });

        services.AddScoped<IQuestionRepository, QuestionRepository>();
        services.AddScoped<IReflexQuestionRepository, ReflexQuestionRepository>();
        services.AddScoped<ISampleSeedImportRepository, SampleSeedImportRepository>();
        services.AddScoped<IQuestionBankUnitOfWork, QuestionBankUnitOfWork>();
        services.AddScoped<ReflexSignalSeeder>();
        services.AddSingleton<ISampleQuestionSeedProvider, EmbeddedSampleQuestionSeedProvider>();

        services.AddScoped<FakeAiQuestionGenerator>();
        services.AddScoped<IAiQuestionGenerator>(serviceProvider =>
        {
            FakeAiQuestionGenerator fakeGenerator = serviceProvider.GetRequiredService<FakeAiQuestionGenerator>();
            IAiQuestionGeneratorContract? contractGenerator = serviceProvider.GetService<IAiQuestionGeneratorContract>();

            if (contractGenerator is null)
            {
                return fakeGenerator;
            }

            return useRealAi || contractGenerator.ProviderName.Length > 0
                ? new RuntimeAwareAiQuestionGenerator(fakeGenerator, contractGenerator)
                : fakeGenerator;
        });

        services.AddScoped<QuestionBankGateway>();
        services.AddScoped<IQuestionBankGateway>(static serviceProvider =>
        {
            QuestionBankGateway inner = serviceProvider.GetRequiredService<QuestionBankGateway>();
            IDistributedCache? cache = serviceProvider.GetService<IDistributedCache>();
            if (cache is null)
            {
                return inner;
            }

            return new CachedQuestionBankGateway(
                inner,
                cache,
                serviceProvider.GetRequiredService<ILogger<CachedQuestionBankGateway>>());
        });

        return services;
    }
}
