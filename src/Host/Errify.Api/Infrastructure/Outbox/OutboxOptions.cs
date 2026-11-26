namespace Errify.Api.Infrastructure.Outbox;

public sealed class OutboxOptions
{
    public int BatchSize { get; set; } = 20;

    public TimeSpan PollingInterval { get; set; } = TimeSpan.FromSeconds(5);

    public int MaxRetries { get; set; } = 3;

    public bool EnableBackgroundPolling { get; set; } = true;
}
