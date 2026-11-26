using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Errify.Api.Infrastructure.Outbox;

public static class OutboxServiceCollectionExtensions
{
    public static IServiceCollection AddErrifyOutboxInfrastructure(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddOptions<OutboxOptions>();
        services.TryAddSingleton<OutboxSaveChangesInterceptor>();
        services.TryAddScoped<IInboxStore, EfCoreInboxStore>();
        services.TryAddSingleton<OutboxProcessor>();

        return services;
    }

    public static IServiceCollection AddErrifyOutbox(
        this IServiceCollection services,
        Action<IServiceProvider, DbContextOptionsBuilder> configureDbContext)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configureDbContext);

        services.AddErrifyOutboxInfrastructure();
        services.AddDbContext<OutboxDbContext>(configureDbContext);
        services.AddScoped<IOutboxDbContext>(static sp => sp.GetRequiredService<OutboxDbContext>());
        services.AddHostedService(static sp => sp.GetRequiredService<OutboxProcessor>());

        return services;
    }

    public static IServiceCollection AddIdempotentNotificationHandler<TNotification, THandler>(
        this IServiceCollection services)
        where TNotification : INotification
        where THandler : class, INotificationHandler<TNotification>
    {
        ArgumentNullException.ThrowIfNull(services);

        Type serviceType = typeof(INotificationHandler<TNotification>);
        Type handlerType = typeof(THandler);

        for (int i = services.Count - 1; i >= 0; i--)
        {
            ServiceDescriptor descriptor = services[i];
            if (descriptor.ServiceType == serviceType && descriptor.ImplementationType == handlerType)
            {
                services.RemoveAt(i);
            }
        }

        services.TryAddScoped<THandler>();

        bool markerExists = services.Any(d =>
            d.ImplementationInstance is IdempotentHandlerRegistration marker &&
            marker.ServiceType == serviceType &&
            marker.ImplementationType == handlerType);

        if (!markerExists)
        {
            services.AddSingleton(new IdempotentHandlerRegistration(serviceType, handlerType));
            services.AddScoped<INotificationHandler<TNotification>>(static sp =>
                new IdempotentNotificationHandler<TNotification>(
                    sp.GetRequiredService<THandler>(),
                    sp.GetRequiredService<IInboxStore>(),
                    sp.GetRequiredService<TimeProvider>()));
        }

        return services;
    }
}
