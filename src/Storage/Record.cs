namespace codecrafters_redis.src.Storage;

public abstract record Record(DateTime? ExpireAt = null)
{
    public bool IsExpired => ExpireAt is not null && DateTime.UtcNow > ExpireAt;
    public abstract string Type { get; }    

}

