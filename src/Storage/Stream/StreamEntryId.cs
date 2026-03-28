
namespace codecrafters_redis.src.Storage.Stream;

public record struct StreamEntryId(long MillisecondsTime, long SequenceNumber) : IComparable<StreamEntryId>, IEquatable<StreamEntryId>
{
    public static StreamEntryId Zero => new(0, 0);
    public static StreamEntryId MaxValue => new(long.MaxValue, long.MaxValue);

    public static StreamEntryId Create(string entryId, StreamEntryId? lastEntryId = null)
    {
        return entryId switch
        {
            "*" => NewId(lastEntryId),
            "0-0" => Zero,
            "+" => MaxValue,
            "-" => Zero,
            _ when entryId.EndsWith("-*") => PartialAutoGenerate(entryId, lastEntryId),
            _ => Parse(entryId)
        };
    }

    private static StreamEntryId PartialAutoGenerate(string entryId, StreamEntryId? lastEntryId)
    {
        var timestampStr = entryId[..^2];
        var timestamp = long.Parse(timestampStr);

        if(timestamp == 0 && lastEntryId is null)
        {
            return new StreamEntryId(0, 1);
        }

        if(timestamp == lastEntryId?.MillisecondsTime)
        {
            return new StreamEntryId(timestamp, lastEntryId.Value.SequenceNumber + 1);
        }
        else
        {
            return new StreamEntryId(timestamp, 0);
        }
    }

    public static StreamEntryId NewId(StreamEntryId? lastEntryId = null)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        return  lastEntryId?.MillisecondsTime == timestamp 
            ? new StreamEntryId(timestamp, lastEntryId.Value.SequenceNumber + 1) 
            : new StreamEntryId(timestamp, 0);
    }
    public static StreamEntryId Parse(string entryId)
    {
        var parts = entryId.Split('-');
        if (parts.Length != 2 || !long.TryParse(parts[0], out var millisecondsTime) || !long.TryParse(parts[1], out var sequenceNumber))
        {
            throw new FormatException($"Invalid StreamEntryId format: '{entryId}'. Expected format is 'millisecondsTime-sequenceNumber'.");
        }

        return new StreamEntryId(millisecondsTime, sequenceNumber);
    }

    public int CompareTo(StreamEntryId lastStreamEntryId)
    {
        return (MillisecondsTime, SequenceNumber).CompareTo((lastStreamEntryId.MillisecondsTime, lastStreamEntryId.SequenceNumber));
    }

    public bool Equals(StreamEntryId other)
    {
        return MillisecondsTime == other.MillisecondsTime && SequenceNumber == other.SequenceNumber;
    }

    public override string ToString()
    {
        return $"{MillisecondsTime}-{SequenceNumber}";
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(MillisecondsTime, SequenceNumber);
    }

    public static bool operator <=(StreamEntryId left, StreamEntryId right) => left.CompareTo(right) <= 0;
    public static bool operator <(StreamEntryId left, StreamEntryId right) => left.CompareTo(right) < 0;
    public static bool operator >=(StreamEntryId left, StreamEntryId right) => left.CompareTo(right) >= 0;
    public static bool operator >(StreamEntryId left, StreamEntryId right) => left.CompareTo(right) > 0 ;

}
