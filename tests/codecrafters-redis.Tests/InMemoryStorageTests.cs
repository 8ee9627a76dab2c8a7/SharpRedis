using codecrafters_redis.src.Models;
using codecrafters_redis.src.Storage;

namespace codecrafters_redis.Tests;

public class InMemoryStorageTests
{
    private static InMemoryStorage CreateStorage() =>
        new(new RedisConfiguration(["--dir", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()), "--dbfilename", "dump.rdb"]));

    [Fact]
    public void SetOverwritesExistingValueAndRemovesOldExpiry()
    {
        using var storage = CreateStorage();
        storage.Set("key", "old", TimeSpan.FromSeconds(-1));
        storage.Set("key", "new", null);

        Assert.Equal("new", storage.Get("key"));
        Assert.True(storage.TryGetRecord<StringRecord>("key", out var record));
        Assert.Null(record!.ExpireAt);
    }

    [Fact]
    public void ExpiredKeysAreAbsentFromReadsAndKeyEnumeration()
    {
        using var storage = CreateStorage();
        storage.Set("expired", "value", TimeSpan.FromSeconds(-1));
        storage.Set("live", "value", null);

        Assert.Null(storage.Get("expired"));
        Assert.False(storage.TryGetRecord<StringRecord>("expired", out _));
        Assert.Equal(new[] { "live" }, storage.GetAllKeys());

        storage.Set("expired-again", "value", TimeSpan.FromSeconds(-1));
        Assert.Equal(new[] { "live" }, storage.GetAllKeys());
    }

    [Fact]
    public void RecordLookupChecksTypeAndStreamIsReused()
    {
        using var storage = CreateStorage();
        storage.Set("string", "value", null);
        var stream = storage.GetOrCreateStream("stream");

        Assert.Same(stream, storage.GetOrCreateStream("stream"));
        Assert.False(storage.TryGetRecord<StreamRecord>("string", out _));
        Assert.True(storage.TryGetRecord<StreamRecord>("stream", out var record));
        Assert.Same(stream, record!.Value);
        Assert.Null(storage.Get("stream"));
    }
}
