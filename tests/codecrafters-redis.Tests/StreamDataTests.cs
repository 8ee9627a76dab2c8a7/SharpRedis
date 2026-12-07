using System.Collections.Immutable;
using codecrafters_redis.src.Storage.Stream;

namespace codecrafters_redis.Tests;

public class StreamDataTests
{
    [Theory]
    [InlineData(10, 2)]
    [InlineData(10, 1)]
    [InlineData(9, 100)]
    public void TryAddEntry_RejectsIdsAtOrBelowLastEntryWithoutChangingStream(long milliseconds, long sequence)
    {
        using var stream = new StreamData();
        var originalId = new StreamEntryId(10, 2);
        var originalFields = ImmutableDictionary<string, string>.Empty.Add("field", "original");
        Assert.True(stream.TryAddEntry(originalId, originalFields));

        var added = stream.TryAddEntry(
            new StreamEntryId(milliseconds, sequence),
            ImmutableDictionary<string, string>.Empty.Add("field", "replacement"));

        Assert.False(added);
        Assert.Equal(originalId, stream.LastEntryId);
        var entry = Assert.Single(stream.Entries);
        Assert.Equal(originalId, entry.Key);
        Assert.Equal("original", entry.Value["field"]);
        Assert.True(stream.TryAddEntry(new StreamEntryId(10, 3), originalFields));
    }

    [Fact]
    public void GetEntriesInRange_IncludesBothEndpoints()
    {
        using var stream = CreateStream();

        var ids = stream.GetEntriesInRange(new StreamEntryId(10, 1), new StreamEntryId(11, 0))
            .Select(entry => entry.Key);

        Assert.Equal(new[] { new StreamEntryId(10, 1), new StreamEntryId(10, 2), new StreamEntryId(11, 0) }, ids);
        Assert.Empty(stream.GetEntriesInRange(new StreamEntryId(11, 0), new StreamEntryId(10, 1)));
    }

    [Fact]
    public void GetEntriesAfter_ExcludesStartIdAndOrdersByTimestampThenSequence()
    {
        using var stream = CreateStream();

        var ids = stream.GetEntriesAfter(new StreamEntryId(10, 1)).Select(entry => entry.Key);

        Assert.Equal(new[] { new StreamEntryId(10, 2), new StreamEntryId(11, 0) }, ids);
        Assert.Empty(stream.GetEntriesAfter(new StreamEntryId(11, 0)));
    }

    private static StreamData CreateStream()
    {
        var stream = new StreamData();
        var fields = ImmutableDictionary<string, string>.Empty.Add("field", "value");
        Assert.True(stream.TryAddEntry(new StreamEntryId(10, 0), fields));
        Assert.True(stream.TryAddEntry(new StreamEntryId(10, 1), fields));
        Assert.True(stream.TryAddEntry(new StreamEntryId(10, 2), fields));
        Assert.True(stream.TryAddEntry(new StreamEntryId(11, 0), fields));
        return stream;
    }
}
