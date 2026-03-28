
using codecrafters_redis.src.Models;
using codecrafters_redis.src.Rdb;
using codecrafters_redis.src.Storage.Stream;
using System.Collections.Concurrent;

namespace codecrafters_redis.src.Storage;

public sealed class InMemoryStorage : IInMemoryStorage, IDisposable
{
    private readonly RedisConfiguration _configuration;
    private readonly ConcurrentDictionary<string, Record> _records = new();
    private bool _disposed;

    public InMemoryStorage(RedisConfiguration redisConfiguration)
    {
        _configuration = redisConfiguration;
        LoadFromRdb();
    }

    public string? Get(string key)
    {
        return TryGetRecord<StringRecord>(key, out var record) ? record.Value : null;
    }

    public bool TryGetRecord<T>(string key, out T? record) where T : Record
    {
        if(_records.TryGetValue(key, out var existingRecord))
        {
            if (existingRecord.IsExpired)
            {
                _records.TryRemove(key, out _);
                record = null;
                return false;
            }

            if(existingRecord is T typedRecord)
            {
                record = typedRecord;
                return true;
            }
        }

        record = null;
        return false;
    }

    public IEnumerable<string> GetAllKeys()
    {
        foreach (var keyValuePair in _records)
        {
            if (keyValuePair.Value.IsExpired)
            {
                _records.TryRemove(keyValuePair.Key, out _);
            }
            else
            {
                yield return keyValuePair.Key;
            }
        }
    }

    public StreamData GetOrCreateStream(string streamKey)
    {
        StreamData stream;

        if (TryGetRecord<StreamRecord>(streamKey, out var record))
        {
            return record.Value;
        }
        stream = new StreamData();
        _records[streamKey] = new StreamRecord(stream);

        return stream;
    }

    public void LoadFromRdb()
    {

        if (string.IsNullOrWhiteSpace(_configuration.Dir) ||
            string.IsNullOrWhiteSpace(_configuration.DbFilename))
        {
            return;
        }


        try
        {
            using var rdbReader = RdbReader.CreateFromFile(_configuration.Dir, _configuration.DbFilename);
            if (rdbReader != null)
            {
                var parser = new RdbParser(rdbReader);
                var keyValues = parser.Parse();
                foreach (var kv in keyValues)
                {
                    Set(kv.Key, kv.Value, null);
                }
            }
        }
        catch (Exception ex)
        {
        }
    }


    public void Set(string key, string value, TimeSpan? expiry)
    {
        DateTime? expireAt = expiry.HasValue ? DateTime.UtcNow + expiry.Value : null;
        var record = new StringRecord(value, expireAt);
        _records[key] = record;
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _records.Clear();
    }

}
