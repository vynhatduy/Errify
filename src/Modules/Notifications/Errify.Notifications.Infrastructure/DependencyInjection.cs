using Errify.Notifications.Application.Abstractions;
using Errify.Notifications.Infrastructure.Email;
using Errify.Notifications.Infrastructure.Persistence;
using Errify.Notifications.Infrastructure.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace Errify.Notifications.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddNotificationsModule(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddDbContext<NotificationDbContext>((serviceProvider, options) =>
        {
            options.UseNpgsql(
                connectionString,
                npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", NotificationDbContext.Schema));

            IEnumerable<IInterceptor> interceptors = serviceProvider.GetServices<SaveChangesInterceptor>();
            options.AddInterceptors(interceptors);
        });

        services.AddOptions<NotificationEmailOptions>()
            .BindConfiguration(NotificationEmailOptions.SectionName);

        services.AddScoped<INotificationRepository, NotificationRepository>();
        services.AddScoped<INotificationUnitOfWork, NotificationUnitOfWork>();
        services.AddScoped<IRealTimeNotificationSender, SignalRRealTimeNotificationSender>();
        services.AddScoped<IEmailNotificationSender, SmtpEmailNotificationSender>();

        return services;
    }
}
