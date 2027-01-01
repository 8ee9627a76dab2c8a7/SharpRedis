using System.Collections.Immutable;
using System.Collections.ObjectModel;

namespace codecrafters_redis.src.Storage.Stream;

public class StreamData : IDisposable
{
    private readonly SortedDictionary<StreamEntryId, ImmutableDictionary<string, string>> _entries = new();
    private StreamEntryId? _lastEntryId;
    private static TaskCompletionSource CreateSignal() => new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile TaskCompletionSource _newEntry = CreateSignal();
    public Task NextEntry => _newEntry.Task;

    public StreamEntryId? LastEntryId 
    {
        get
        {
            _lock.EnterReadLock();
            try
            {
                return _lastEntryId;
            }
            finally
            {
                _lock.ExitReadLock();
            }

        }
    }
    private readonly ReaderWriterLockSlim _lock = new();
    public IReadOnlyDictionary<StreamEntryId, ImmutableDictionary<string, string>> Entries 
    {
        get
        {
            _lock.EnterReadLock();
            try
            {
                return new ReadOnlyDictionary<StreamEntryId, ImmutableDictionary<string, string>>(_entries);
            }
            finally
            {
                _lock.ExitReadLock();
            }
        }
    }

    public bool TryAddEntry(StreamEntryId Id, ImmutableDictionary<string, string> fields)
    {
        _lock.EnterWriteLock();

        try
        {
            if (Id <= _lastEntryId)
                return false;
            _entries.Add(Id, fields);
            _lastEntryId = Id;
            var previous = _newEntry;
            _newEntry = CreateSignal();
            previous.SetResult();
            
            return true;
        }
        finally
        {
            _lock.ExitWriteLock();
        }
    }

    public IEnumerable<KeyValuePair<StreamEntryId, ImmutableDictionary<string, string>>> GetEntriesInRange(StreamEntryId startId, StreamEntryId endId)
    {
        _lock.EnterReadLock();
        try
        {
            return _entries.Where(entry => entry.Key >= startId && entry.Key <= endId).ToList();
        }
        finally
        {
            _lock.ExitReadLock();
        }
    }

    public List<KeyValuePair<StreamEntryId, ImmutableDictionary<string, string>>> GetEntriesAfter(StreamEntryId startId)
    {
        _lock.EnterReadLock();
        try
        {
            return _entries.Where(entry => entry.Key > startId).ToList();
        }   
        finally { _lock.ExitReadLock(); }
    }

    public void Dispose()
    {
       _lock.Dispose();
    }
}
