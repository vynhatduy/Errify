using Microsoft.Extensions.Caching.Memory;

namespace Errify.Api.Infrastructure;

public sealed record GuestQuotaStatus(
    int UsedAttempts,
    int MaxAttempts,
    int RemainingAttempts,
    bool IsLimitReached);

public interface IGuestPracticeQuotaStore
{
    int MaxAttempts { get; }

    GuestQuotaStatus GetStatus(string guestKey);

    (bool Allowed, GuestQuotaStatus Status) TryConsume(string guestKey);
}

public sealed class GuestPracticeQuotaStore : IGuestPracticeQuotaStore, IDisposable
{
    public const int DefaultMaxGuestAttempts = 3;
    private const int MaxTrackedKeys = 50_000;
    private static readonly TimeSpan WindowDuration = TimeSpan.FromHours(24);

    private readonly MemoryCache _entries = new(new MemoryCacheOptions { SizeLimit = MaxTrackedKeys });
    private readonly TimeProvider _timeProvider;

    public GuestPracticeQuotaStore(TimeProvider timeProvider)
    {
        _timeProvider = timeProvider;
    }

    public int MaxAttempts => DefaultMaxGuestAttempts;

    public GuestQuotaStatus GetStatus(string guestKey)
    {
        string normalizedKey = NormalizeKey(guestKey);
        DateTimeOffset now = _timeProvider.GetUtcNow();

        if (!_entries.TryGetValue(normalizedKey, out GuestEntry? entry) || entry is null)
        {
            return BuildStatus(0);
        }

        lock (entry.SyncRoot)
        {
            if (now - entry.LastUpdatedUtc >= WindowDuration)
            {
                entry.Count = 0;
                entry.LastUpdatedUtc = now;
            }

            return BuildStatus(entry.Count);
        }
    }

    public (bool Allowed, GuestQuotaStatus Status) TryConsume(string guestKey)
    {
        string normalizedKey = NormalizeKey(guestKey);
        DateTimeOffset now = _timeProvider.GetUtcNow();

        GuestEntry entry = _entries.GetOrCreate(normalizedKey, cacheEntry =>
        {
            cacheEntry.AbsoluteExpirationRelativeToNow = WindowDuration;
            cacheEntry.Size = 1;
            return new GuestEntry(now);
        })!;

        lock (entry.SyncRoot)
        {
            if (now - entry.LastUpdatedUtc >= WindowDuration)
            {
                entry.Count = 0;
            }

            if (entry.Count >= MaxAttempts)
            {
                return (false, BuildStatus(entry.Count));
            }

            entry.Count++;
            entry.LastUpdatedUtc = now;
            return (true, BuildStatus(entry.Count));
        }
    }

    public void Dispose()
    {
        _entries.Dispose();
    }

    private GuestQuotaStatus BuildStatus(int used)
    {
        int clampedUsed = Math.Clamp(used, 0, MaxAttempts);
        int remaining = Math.Max(0, MaxAttempts - clampedUsed);
        return new GuestQuotaStatus(clampedUsed, MaxAttempts, remaining, remaining == 0);
    }

    private static string NormalizeKey(string guestKey)
    {
        return string.IsNullOrWhiteSpace(guestKey) ? "anonymous" : guestKey.Trim();
    }

    private sealed class GuestEntry
    {
        public GuestEntry(DateTimeOffset now)
        {
            LastUpdatedUtc = now;
        }

        public object SyncRoot { get; } = new();

        public int Count { get; set; }

        public DateTimeOffset LastUpdatedUtc { get; set; }
    }
}
