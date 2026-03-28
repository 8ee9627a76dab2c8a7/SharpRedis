namespace codecrafters_redis.src.Storage;

public sealed record StringRecord(string Value, DateTime? ExpireAt = null) : Record(ExpireAt)
{
    public override string Type => "string";
}
