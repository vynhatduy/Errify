using Errify.QuestionBank.Application.Abstractions;
using Errify.QuestionBank.Contracts;
using Errify.QuestionBank.Infrastructure.AI;
using Errify.QuestionBank.Infrastructure.Contracts;
using Errify.QuestionBank.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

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
        services.AddScoped<IQuestionBankUnitOfWork, QuestionBankUnitOfWork>();

        if (useRealAi)
        {
            services.AddScoped<IAiQuestionGenerator, ContractBackedAiQuestionGenerator>();
        }
        else
        {
            services.AddScoped<IAiQuestionGenerator, FakeAiQuestionGenerator>();
        }

        services.AddScoped<IQuestionBankGateway, QuestionBankGateway>();

        return services;
    }
}
