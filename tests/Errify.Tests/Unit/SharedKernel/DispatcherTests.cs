using Errify.Api.Infrastructure;
using Errify.SharedKernel.Domain;
using Errify.SharedKernel.Exceptions;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Results;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;

namespace Errify.Tests.Unit.SharedKernel;

[Trait("Category", "Unit")]
public sealed class DispatcherTests
{
    [Fact]
    public async Task SendAsync_WithResponse_ShouldInvokeRegisteredHandlerAndReturnResult()
    {
        using ServiceProvider provider = new ServiceCollection()
            .AddScoped<IDispatcher, Dispatcher>()
            .AddScoped<IRequestHandler<EchoQuery, string>, EchoQueryHandler>()
            .BuildServiceProvider();

        IDispatcher dispatcher = provider.GetRequiredService<IDispatcher>();

        string response = await dispatcher.SendAsync(new EchoQuery("Errify"));

        response.Should().Be("Echo: Errify");
    }

    [Fact]
    public async Task SendAsync_WithoutResponse_ShouldInvokeRegisteredVoidHandler()
    {
        var tracker = new ExecutionTracker();
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton(tracker)
            .AddScoped<IDispatcher, Dispatcher>()
            .AddScoped<IRequestHandler<RecordCommand>, RecordCommandHandler>()
            .BuildServiceProvider();

        IDispatcher dispatcher = provider.GetRequiredService<IDispatcher>();

        await dispatcher.SendAsync(new RecordCommand("step-1"));

        tracker.Events.Should().ContainSingle().Which.Should().Be("command:step-1");
    }

    [Fact]
    public async Task SendAsync_WhenHandlerMissing_ShouldThrowInvalidOperationException()
    {
        using ServiceProvider provider = new ServiceCollection()
            .AddScoped<IDispatcher, Dispatcher>()
            .BuildServiceProvider();

        IDispatcher dispatcher = provider.GetRequiredService<IDispatcher>();

        Func<Task> typedAct = () => dispatcher.SendAsync(new UnhandledQuery());
        Func<Task> voidAct = () => dispatcher.SendAsync(new UnhandledCommand());

        await typedAct.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage($"*{nameof(UnhandledQuery)}*");
        await voidAct.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage($"*{nameof(UnhandledCommand)}*");
    }

    [Fact]
    public async Task SendAsync_WhenHandlerThrowsDomainException_ShouldPropagateDirectly()
    {
        using ServiceProvider provider = new ServiceCollection()
            .AddScoped<IDispatcher, Dispatcher>()
            .AddScoped<IRequestHandler<FailingQuery, string>, FailingQueryHandler>()
            .BuildServiceProvider();

        IDispatcher dispatcher = provider.GetRequiredService<IDispatcher>();

        Func<Task> act = () => dispatcher.SendAsync(new FailingQuery());

        DomainException exception = (await act.Should().ThrowAsync<DomainException>()).Which;
        exception.ErrorCode.Should().Be("Dispatcher.DomainFailure");
    }

    [Fact]
    public async Task PublishAsync_ShouldInvokeAllHandlersInOrder()
    {
        var tracker = new ExecutionTracker();
        var occurredOnUtc = new DateTimeOffset(2026, 11, 26, 15, 30, 0, TimeSpan.Zero);
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton(tracker)
            .AddScoped<IDispatcher, Dispatcher>()
            .AddScoped<INotificationHandler<SampleNotification>, FirstNotificationHandler>()
            .AddScoped<INotificationHandler<SampleNotification>, SecondNotificationHandler>()
            .BuildServiceProvider();

        IDispatcher dispatcher = provider.GetRequiredService<IDispatcher>();

        await dispatcher.PublishAsync(new SampleNotification(occurredOnUtc, "created"));

        tracker.Events.Should().ContainInOrder("first:created", "second:created");
    }

    [Fact]
    public async Task PublishAsync_WhenPassedAsBaseDomainEvent_ShouldDispatchToConcreteHandlers()
    {
        var tracker = new ExecutionTracker();
        var occurredOnUtc = new DateTimeOffset(2026, 11, 26, 15, 30, 0, TimeSpan.Zero);
        DomainEvent domainEvent = new SampleNotification(occurredOnUtc, "polymorphic");

        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton(tracker)
            .AddScoped<IDispatcher, Dispatcher>()
            .AddScoped<INotificationHandler<SampleNotification>, FirstNotificationHandler>()
            .BuildServiceProvider();

        IDispatcher dispatcher = provider.GetRequiredService<IDispatcher>();

        await dispatcher.PublishAsync(domainEvent);

        tracker.Events.Should().ContainSingle().Which.Should().Be("first:polymorphic");
    }

    [Fact]
    public async Task PublishAsync_WhenNoHandlersRegistered_ShouldCompleteCleanly()
    {
        using ServiceProvider provider = new ServiceCollection()
            .AddScoped<IDispatcher, Dispatcher>()
            .BuildServiceProvider();

        IDispatcher dispatcher = provider.GetRequiredService<IDispatcher>();
        var notification = new SampleNotification(new DateTimeOffset(2026, 11, 26, 15, 30, 0, TimeSpan.Zero), "ignored");

        Func<Task> act = () => dispatcher.PublishAsync(notification);

        await act.Should().NotThrowAsync();
    }

    [Fact]
    public async Task AddErrifyDispatcher_ShouldRegisterInterfacesAndScanHandlersFromAssembly()
    {
        var tracker = new ExecutionTracker();
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton(tracker)
            .AddErrifyDispatcher(typeof(DispatcherTests).Assembly)
            .BuildServiceProvider();

        using IServiceScope scope = provider.CreateScope();
        IDispatcher dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();
        ISender sender = scope.ServiceProvider.GetRequiredService<ISender>();
        IPublisher publisher = scope.ServiceProvider.GetRequiredService<IPublisher>();

        sender.Should().BeSameAs(dispatcher);
        publisher.Should().BeSameAs(dispatcher);

        string echoed = await sender.SendAsync(new EchoQuery("AutoScan"));
        await publisher.PublishAsync(new SampleNotification(new DateTimeOffset(2026, 11, 26, 15, 30, 0, TimeSpan.Zero), "scanned"));

        echoed.Should().Be("Echo: AutoScan");
        tracker.Events.Should().ContainInOrder("first:scanned", "second:scanned");
    }

    private sealed class ExecutionTracker
    {
        public List<string> Events { get; } = [];
    }

    private sealed record EchoQuery(string Value) : IRequest<string>;

    private sealed class EchoQueryHandler : IRequestHandler<EchoQuery, string>
    {
        public Task<string> HandleAsync(EchoQuery request, CancellationToken cancellationToken = default)
        {
            return Task.FromResult($"Echo: {request.Value}");
        }
    }

    private sealed record RecordCommand(string Name) : IRequest;

    private sealed class RecordCommandHandler(ExecutionTracker tracker) : IRequestHandler<RecordCommand>
    {
        public Task HandleAsync(RecordCommand request, CancellationToken cancellationToken = default)
        {
            tracker.Events.Add($"command:{request.Name}");
            return Task.CompletedTask;
        }
    }

    private sealed record UnhandledQuery : IRequest<int>;

    private sealed record UnhandledCommand : IRequest;

    private sealed record FailingQuery : IRequest<string>;

    private sealed class FailingQueryHandler : IRequestHandler<FailingQuery, string>
    {
        public Task<string> HandleAsync(FailingQuery request, CancellationToken cancellationToken = default)
        {
            throw new DomainException(new Error("Dispatcher.DomainFailure", "Expected domain failure."));
        }
    }

    private sealed record SampleNotification(DateTimeOffset OccurredOnUtc, string Label) : DomainEvent(OccurredOnUtc);

    private sealed class FirstNotificationHandler(ExecutionTracker tracker) : INotificationHandler<SampleNotification>
    {
        public Task HandleAsync(SampleNotification notification, CancellationToken cancellationToken = default)
        {
            tracker.Events.Add($"first:{notification.Label}");
            return Task.CompletedTask;
        }
    }

    private sealed class SecondNotificationHandler(ExecutionTracker tracker) : INotificationHandler<SampleNotification>
    {
        public Task HandleAsync(SampleNotification notification, CancellationToken cancellationToken = default)
        {
            tracker.Events.Add($"second:{notification.Label}");
            return Task.CompletedTask;
        }
    }
}
