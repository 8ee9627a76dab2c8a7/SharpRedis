using codecrafters_redis.src.Storage.Stream;

namespace codecrafters_redis.src.Storage;

public interface IInMemoryStorage
{
    IEnumerable<string> GetAllKeys();
    string? Get(string key);
    void Set(string key, string value, TimeSpan? expiry);
    void LoadFromRdb();
    StreamData GetOrCreateStream(string streamKey);
    bool TryGetRecord<T>(string key, out T? record) where T : Record;
}