using System.Collections.Concurrent;

namespace Errify.SharedKernel.Messaging;

public sealed class Dispatcher : IDispatcher
{
    private static readonly ConcurrentDictionary<(Type RequestType, Type ResponseType), object> TypedRequestWrappers = new();
    private static readonly ConcurrentDictionary<Type, VoidRequestHandlerWrapper> VoidRequestWrappers = new();
    private static readonly ConcurrentDictionary<Type, NotificationHandlerWrapper> NotificationWrappers = new();

    private readonly IServiceProvider _serviceProvider;

    public Dispatcher(IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        _serviceProvider = serviceProvider;
    }

    public Task<TResponse> SendAsync<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var wrapper = (RequestHandlerWrapper<TResponse>)TypedRequestWrappers.GetOrAdd(
            (request.GetType(), typeof(TResponse)),
            static key =>
            {
                Type wrapperType = typeof(RequestHandlerWrapperImpl<,>).MakeGenericType(key.RequestType, key.ResponseType);
                return Activator.CreateInstance(wrapperType)
                    ?? throw new InvalidOperationException($"Failed to create request handler wrapper for {key.RequestType.Name}.");
            });

        return wrapper.HandleAsync(request, _serviceProvider, cancellationToken);
    }

    public Task SendAsync(
        IRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        VoidRequestHandlerWrapper wrapper = VoidRequestWrappers.GetOrAdd(
            request.GetType(),
            static requestType =>
            {
                Type wrapperType = typeof(VoidRequestHandlerWrapperImpl<>).MakeGenericType(requestType);
                return (VoidRequestHandlerWrapper)(Activator.CreateInstance(wrapperType)
                    ?? throw new InvalidOperationException($"Failed to create request handler wrapper for {requestType.Name}."));
            });

        return wrapper.HandleAsync(request, _serviceProvider, cancellationToken);
    }

    public Task PublishAsync<TNotification>(
        TNotification notification,
        CancellationToken cancellationToken = default)
        where TNotification : INotification
    {
        ArgumentNullException.ThrowIfNull(notification);

        NotificationHandlerWrapper wrapper = NotificationWrappers.GetOrAdd(
            notification.GetType(),
            static notificationType =>
            {
                Type wrapperType = typeof(NotificationHandlerWrapperImpl<>).MakeGenericType(notificationType);
                return (NotificationHandlerWrapper)(Activator.CreateInstance(wrapperType)
                    ?? throw new InvalidOperationException($"Failed to create notification handler wrapper for {notificationType.Name}."));
            });

        return wrapper.HandleAsync(notification, _serviceProvider, cancellationToken);
    }

    private abstract class RequestHandlerWrapper<TResponse>
    {
        public abstract Task<TResponse> HandleAsync(
            IRequest<TResponse> request,
            IServiceProvider serviceProvider,
            CancellationToken cancellationToken);
    }

    private sealed class RequestHandlerWrapperImpl<TRequest, TResponse> : RequestHandlerWrapper<TResponse>
        where TRequest : IRequest<TResponse>
    {
        public override Task<TResponse> HandleAsync(
            IRequest<TResponse> request,
            IServiceProvider serviceProvider,
            CancellationToken cancellationToken)
        {
            if (serviceProvider.GetService(typeof(IRequestHandler<TRequest, TResponse>))
                is not IRequestHandler<TRequest, TResponse> handler)
            {
                throw new InvalidOperationException($"No request handler registered for {typeof(TRequest).FullName}.");
            }

            return handler.HandleAsync((TRequest)request, cancellationToken);
        }
    }

    private abstract class VoidRequestHandlerWrapper
    {
        public abstract Task HandleAsync(
            IRequest request,
            IServiceProvider serviceProvider,
            CancellationToken cancellationToken);
    }

    private sealed class VoidRequestHandlerWrapperImpl<TRequest> : VoidRequestHandlerWrapper
        where TRequest : IRequest
    {
        public override Task HandleAsync(
            IRequest request,
            IServiceProvider serviceProvider,
            CancellationToken cancellationToken)
        {
            if (serviceProvider.GetService(typeof(IRequestHandler<TRequest>))
                is not IRequestHandler<TRequest> handler)
            {
                throw new InvalidOperationException($"No request handler registered for {typeof(TRequest).FullName}.");
            }

            return handler.HandleAsync((TRequest)request, cancellationToken);
        }
    }

    private abstract class NotificationHandlerWrapper
    {
        public abstract Task HandleAsync(
            INotification notification,
            IServiceProvider serviceProvider,
            CancellationToken cancellationToken);
    }

    private sealed class NotificationHandlerWrapperImpl<TNotification> : NotificationHandlerWrapper
        where TNotification : INotification
    {
        public override async Task HandleAsync(
            INotification notification,
            IServiceProvider serviceProvider,
            CancellationToken cancellationToken)
        {
            if (serviceProvider.GetService(typeof(IEnumerable<INotificationHandler<TNotification>>))
                is not IEnumerable<INotificationHandler<TNotification>> handlers)
            {
                return;
            }

            var typedNotification = (TNotification)notification;
            foreach (INotificationHandler<TNotification> handler in handlers)
            {
                await handler.HandleAsync(typedNotification, cancellationToken).ConfigureAwait(false);
            }
        }
    }
}
