using codecrafters_redis.src.Storage.Stream;

namespace codecrafters_redis.Tests;

public class StreamEntryIdTests
{
    [Theory]
    [InlineData("0-*", 0, 1)]
    [InlineData("42-*", 42, 0)]
    public void PartialAutoIdUsesCorrectInitialSequence(string input, long time, long sequence)
    {
        Assert.Equal(new StreamEntryId(time, sequence), StreamEntryId.Create(input));
    }

    [Fact]
    public void PartialAutoIdIncrementsSequenceAtSameTimestamp()
    {
        Assert.Equal(new StreamEntryId(42, 8), StreamEntryId.Create("42-*", new StreamEntryId(42, 7)));
        Assert.Equal(new StreamEntryId(43, 0), StreamEntryId.Create("43-*", new StreamEntryId(42, 7)));
    }

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("1-2-3")]
    [InlineData("a-2")]
    [InlineData("1-b")]
    public void ParseRejectsMalformedIds(string value)
    {
        Assert.Throws<FormatException>(() => StreamEntryId.Parse(value));
    }

    [Fact]
    public void ComparisonPrioritizesTimestampOverSequence()
    {
        Assert.True(new StreamEntryId(10, 99) < new StreamEntryId(11, 0));
        Assert.True(new StreamEntryId(10, 1) < new StreamEntryId(10, 2));
        Assert.Equal("10-2", StreamEntryId.Parse("10-2").ToString());
    }
}
