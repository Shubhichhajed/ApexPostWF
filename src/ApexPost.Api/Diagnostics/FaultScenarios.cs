using System.Collections.Concurrent;

namespace ApexPost.Api.Diagnostics;

/// <summary>
/// Week 6 A4 (DEBUGGING-LOG.md, investigation 3). Deliberate, clearly labelled reproductions used to practise
/// memory-dump analysis. They are mapped only when ASPNETCORE_ENVIRONMENT=Development AND
/// Diagnostics:EnableFaultScenarios=true, and they never touch real data.
/// </summary>
public static class FaultScenarios
{
    public const string EnabledKey = "Diagnostics:EnableFaultScenarios";

    public static void MapFaultScenarios(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (!app.Environment.IsDevelopment() || !app.Configuration.GetValue<bool>(EnabledKey))
            return;

        var group = app.MapGroup("/dev/diagnostics").AllowAnonymous().ExcludeFromDescription();

        // Leak: every call parks a 256 KB buffer in a static list that is never trimmed (the original bug).
        group.MapPost("/replay-cache/unbounded", () =>
        {
            UnboundedReplayCache.Add(Guid.NewGuid().ToString("N"), new byte[256 * 1024]);
            return Results.Ok(new { entries = UnboundedReplayCache.Count });
        });

        // Fix: the same workload with a capacity-bounded cache; memory stays flat.
        group.MapPost("/replay-cache/bounded", (BoundedReplayCache cache) =>
        {
            cache.Add(Guid.NewGuid().ToString("N"), new byte[256 * 1024]);
            return Results.Ok(new { entries = cache.Count });
        });

        // Hung threads: sync-over-async. Each request blocks a thread-pool thread on .Result for 5 s.
        group.MapGet("/sync-over-async", () =>
        {
            // Deliberate: this endpoint exists to show blocked thread-pool threads in a dump.
            var value = SlowLookupAsync().Result;
            return Results.Ok(new { value });
        });

        // Fix: the same lookup awaited; the thread returns to the pool while waiting.
        group.MapGet("/async", async () => Results.Ok(new { value = await SlowLookupAsync() }));
    }

    private static async Task<int> SlowLookupAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(5));
        return 42;
    }
}

/// <summary>The leaking version: a static dictionary that only ever grows. Kept only for the dump exercise.</summary>
public static class UnboundedReplayCache
{
    private static readonly ConcurrentDictionary<string, byte[]> Entries = new();

    public static int Count => Entries.Count;

    public static void Add(string key, byte[] payload) => Entries[key] = payload;
}

/// <summary>
/// The fix: a cache with a fixed capacity that evicts the oldest entry first, so its memory is bounded no
/// matter how many requests arrive. Registered as a singleton.
/// </summary>
public sealed class BoundedReplayCache(int capacity = BoundedReplayCache.DefaultCapacity)
{
    public const int DefaultCapacity = 64;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, byte[]> _entries = new(StringComparer.Ordinal);
    private readonly Queue<string> _order = new();

    public int Capacity { get; } = capacity > 0 ? capacity : throw new ArgumentOutOfRangeException(nameof(capacity));

    public int Count
    {
        get
        {
            lock (_gate)
                return _entries.Count;
        }
    }

    public void Add(string key, byte[] payload)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(payload);
        lock (_gate)
        {
            if (_entries.ContainsKey(key))
            {
                _entries[key] = payload;
                return;
            }

            while (_entries.Count >= Capacity && _order.TryDequeue(out var oldest))
                _entries.Remove(oldest);

            _entries[key] = payload;
            _order.Enqueue(key);
        }
    }
}
