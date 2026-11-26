using System.Text.Json;
using Errify.SharedKernel.Messaging;
using Errify.SharedKernel.Outbox;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Errify.Api.Infrastructure.Outbox;

public sealed class OutboxProcessor : BackgroundService
{
    private const int MaxErrorLength = 4000;
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<OutboxProcessor> _logger;
    private readonly OutboxOptions _options;

    public OutboxProcessor(
        IServiceScopeFactory scopeFactory,
        TimeProvider timeProvider,
        ILogger<OutboxProcessor> logger,
        IOptions<OutboxOptions> options)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(logger);
        ArgumentNullException.ThrowIfNull(options);

        OutboxOptions value = options.Value;
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value.BatchSize, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(value.MaxRetries, 0);

        _scopeFactory = scopeFactory;
        _timeProvider = timeProvider;
        _logger = logger;
        _options = value;
    }

    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken = default)
    {
        List<Guid> pendingIds;
        await using (AsyncServiceScope queryScope = _scopeFactory.CreateAsyncScope())
        {
            IOutboxDbContext queryDb = queryScope.ServiceProvider.GetRequiredService<IOutboxDbContext>();
            pendingIds = await queryDb.OutboxMessages
                .AsNoTracking()
                .Where(m => m.ProcessedOnUtc == null && m.RetryCount < _options.MaxRetries)
                .OrderBy(static m => m.OccurredOnUtc)
                .Select(static m => m.Id)
                .Take(_options.BatchSize)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false);
        }

        if (pendingIds.Count == 0)
        {
            return 0;
        }

        int processedCount = 0;

        foreach (Guid messageId in pendingIds)
        {
            bool succeeded = await ProcessSingleMessageAsync(messageId, cancellationToken).ConfigureAwait(false);
            if (succeeded)
            {
                processedCount++;
            }
        }

        return processedCount;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_options.EnableBackgroundPolling)
        {
            return;
        }

        TimeSpan interval = _options.PollingInterval > TimeSpan.Zero
            ? _options.PollingInterval
            : TimeSpan.FromSeconds(5);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ProcessBatchAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected failure in OutboxProcessor polling loop.");
            }

            try
            {
                await Task.Delay(interval, _timeProvider, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task<bool> ProcessSingleMessageAsync(Guid messageId, CancellationToken cancellationToken)
    {
        try
        {
            await using AsyncServiceScope messageScope = _scopeFactory.CreateAsyncScope();
            IOutboxDbContext dbContext = messageScope.ServiceProvider.GetRequiredService<IOutboxDbContext>();
            IDispatcher dispatcher = messageScope.ServiceProvider.GetRequiredService<IDispatcher>();

            OutboxMessage? message = await dbContext.OutboxMessages
                .SingleOrDefaultAsync(m => m.Id == messageId, cancellationToken)
                .ConfigureAwait(false);

            if (message is null || message.ProcessedOnUtc is not null || message.RetryCount >= _options.MaxRetries)
            {
                return false;
            }

            INotification notification = DeserializeNotification(message);
            await dispatcher.PublishAsync(notification, cancellationToken).ConfigureAwait(false);

            message.MarkProcessed(_timeProvider.GetUtcNow());
            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to process outbox message {OutboxMessageId}", messageId);
            await RecordFailureInCleanScopeAsync(messageId, ex.Message, cancellationToken).ConfigureAwait(false);
            return false;
        }
    }

    private async Task RecordFailureInCleanScopeAsync(
        Guid messageId,
        string errorMessage,
        CancellationToken cancellationToken)
    {
        await using AsyncServiceScope failureScope = _scopeFactory.CreateAsyncScope();
        IOutboxDbContext failureDb = failureScope.ServiceProvider.GetRequiredService<IOutboxDbContext>();

        OutboxMessage? message = await failureDb.OutboxMessages
            .SingleOrDefaultAsync(m => m.Id == messageId, cancellationToken)
            .ConfigureAwait(false);

        if (message is null)
        {
            return;
        }

        message.MarkFailed(TruncateError(errorMessage));
        await failureDb.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private static INotification DeserializeNotification(OutboxMessage message)
    {
        Type? notificationType = ResolveType(message.Type);
        if (notificationType is null || !typeof(INotification).IsAssignableFrom(notificationType))
        {
            throw new InvalidOperationException($"Unable to resolve INotification type '{message.Type}'.");
        }

        object? deserialized = JsonSerializer.Deserialize(message.Content, notificationType, SerializerOptions);
        if (deserialized is not INotification notification)
        {
            throw new InvalidOperationException($"Deserialized outbox content for '{message.Type}' was null or invalid.");
        }

        return notification;
    }

    private static Type? ResolveType(string typeName)
    {
        Type? resolved = Type.GetType(typeName);
        if (resolved is not null)
        {
            return resolved;
        }

        foreach (System.Reflection.Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            resolved = assembly.GetType(typeName);
            if (resolved is not null)
            {
                return resolved;
            }
        }

        return null;
    }

    private static string TruncateError(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return "Unknown outbox processing error.";
        }

        return message.Length <= MaxErrorLength
            ? message
            : message[..MaxErrorLength];
    }
}
