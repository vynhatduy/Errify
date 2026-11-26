using System.Reflection;
using Errify.SharedKernel.Messaging;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Errify.Api.Infrastructure;

public static class DispatcherServiceCollectionExtensions
{
    private static readonly Type[] HandlerInterfaceTypes =
    [
        typeof(IRequestHandler<>),
        typeof(IRequestHandler<,>),
        typeof(INotificationHandler<>)
    ];

    public static IServiceCollection AddErrifyDispatcher(
        this IServiceCollection services,
        params Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assemblies);

        services.TryAddScoped<IDispatcher, Dispatcher>();
        services.TryAddScoped<ISender>(static sp => sp.GetRequiredService<IDispatcher>());
        services.TryAddScoped<IPublisher>(static sp => sp.GetRequiredService<IDispatcher>());

        Assembly[] targetAssemblies = assemblies.Length > 0
            ? assemblies
            : [typeof(DispatcherServiceCollectionExtensions).Assembly];

        foreach (Assembly assembly in targetAssemblies.Distinct())
        {
            RegisterHandlersFromAssembly(services, assembly);
        }

        return services;
    }

    private static void RegisterHandlersFromAssembly(IServiceCollection services, Assembly assembly)
    {
        foreach (Type implementationType in assembly.DefinedTypes
                     .Where(static type => type is { IsClass: true, IsAbstract: false, IsGenericTypeDefinition: false }))
        {
            foreach (Type serviceType in implementationType.GetInterfaces()
                         .Where(static iface => iface.IsGenericType &&
                                                Array.Exists(HandlerInterfaceTypes, openType => openType == iface.GetGenericTypeDefinition())))
            {
                bool alreadyRegistered = services.Any(descriptor =>
                    (descriptor.ServiceType == serviceType && descriptor.ImplementationType == implementationType) ||
                    (descriptor.ImplementationInstance is IdempotentHandlerRegistration marker &&
                     marker.ServiceType == serviceType &&
                     marker.ImplementationType == implementationType));

                if (!alreadyRegistered)
                {
                    services.AddScoped(serviceType, implementationType);
                }
            }
        }
    }
}

internal sealed record IdempotentHandlerRegistration(Type ServiceType, Type ImplementationType);
