namespace Errify.SharedKernel.Messaging;

public interface ISender
{
    Task<TResponse> SendAsync<TResponse>(
        IRequest<TResponse> request,
        CancellationToken cancellationToken = default);

    Task SendAsync(
        IRequest request,
        CancellationToken cancellationToken = default);
}

public interface IPublisher
{
    Task PublishAsync<TNotification>(
        TNotification notification,
        CancellationToken cancellationToken = default)
        where TNotification : INotification;
}

public interface IDispatcher : ISender, IPublisher;
