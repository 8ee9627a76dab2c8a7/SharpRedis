using System.Collections.Concurrent;
using System.Collections.Immutable;

namespace codecrafters_redis.src.Storage.Stream;

/// <summary>
/// Manages blocking waiters for a single stream key.
/// XREAD BLOCK registers a waiter here; XADD notifies all waiters.
/// </summary>
internal sealed class StreamWaitQueue : IDisposable
{
    private readonly ConcurrentQueue<StreamWaiter> _waiters = new();
    private volatile bool _disposed;

    /// <summary>
    /// Registers a waiter that will be resolved when an entry with Id > afterId is added.
    /// Returns the first matching entry, or null on timeout/cancellation.
    /// </summary>
    public async Task<KeyValuePair<StreamEntryId, ImmutableDictionary<string, string>>?> WaitAsync(
        StreamEntryId afterId,
        CancellationToken cancellationToken)
    {
        if (_disposed) return null;

        using var waiter = new StreamWaiter(afterId);
        _waiters.Enqueue(waiter);

        return await waiter.WaitAsync(cancellationToken);
    }

    /// <summary>
    /// Called by XADD after a new entry is written. Resolves all eligible waiters.
    /// </summary>
    public void NotifyNewEntry(StreamEntryId newId, ImmutableDictionary<string, string> fields)
    {
        if (_disposed) return;

        var initialCount = _waiters.Count;
        var processed = 0;

        while (processed < initialCount && _waiters.TryDequeue(out var waiter))
        {
            processed++;
            if (!waiter.TryComplete(newId, fields))
                _waiters.Enqueue(waiter);
        }
    }

    public void Dispose()
    {
        _disposed = true;
        while (_waiters.TryDequeue(out var waiter))
            waiter.Dispose();
    }
}

internal sealed class StreamWaiter : IDisposable
{
    private readonly StreamEntryId _afterId;
    private readonly TaskCompletionSource<KeyValuePair<StreamEntryId, ImmutableDictionary<string, string>>?> _tcs = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool _disposed;

    public StreamWaiter(StreamEntryId afterId)
    {
        _afterId = afterId;
    }

    public Task<KeyValuePair<StreamEntryId, ImmutableDictionary<string, string>>?> WaitAsync(CancellationToken cancellationToken)
    {
        if (_disposed)
            return Task.FromResult<KeyValuePair<StreamEntryId, ImmutableDictionary<string, string>>?>(null);

        cancellationToken.Register(() => _tcs.TrySetResult(null));
        return _tcs.Task;
    }

    public bool TryComplete(StreamEntryId newId, ImmutableDictionary<string, string> fields)
    {
        if (_disposed || newId <= _afterId)
            return false;

        return _tcs.TrySetResult(new KeyValuePair<StreamEntryId, ImmutableDictionary<string, string>>(newId, fields));
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _tcs.TrySetResult(null);
    }
}
