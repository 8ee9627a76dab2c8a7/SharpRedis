using codecrafters_redis.src.Storage.Stream;

namespace codecrafters_redis.src.Storage;

public sealed record StreamRecord(StreamData Value, DateTime? ExpireAt = null) : Record(ExpireAt)
{
    public override string Type => "stream";
}
