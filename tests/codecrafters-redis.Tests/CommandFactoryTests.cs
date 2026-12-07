using codecrafters_redis.src.Commands;

namespace codecrafters_redis.Tests;

public class CommandFactoryTests
{
    private readonly CommandFactory _factory = new();

    [Theory]
    [InlineData("PX")]
    [InlineData("px")]
    public void SetParsesExpiryInMilliseconds(string option)
    {
        var command = Assert.IsType<SetCommand>(_factory.CreateCommand("SET", ["key", "value", option, "250"]));

        Assert.Equal("key", command.Key);
        Assert.Equal("value", command.Value);
        Assert.Equal(TimeSpan.FromMilliseconds(250), command.ExpiryMs);
    }

    [Fact]
    public void XReadPairsEachKeyWithItsIdAndParsesOptions()
    {
        var command = Assert.IsType<XReadCommand>(_factory.CreateCommand("XREAD",
            ["count", "2", "block", "0", "streams", "first", "second", "1-0", "2-0"]));

        Assert.Equal(2, command.Count);
        Assert.Equal(0, command.BlockMs);
        Assert.True(command.IsBlocking);
        Assert.Equal(new[] { new StreamReadRequest("first", "1-0"), new StreamReadRequest("second", "2-0") }, command.Streams);
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("STREAMS")]
    [InlineData("STREAMS", "key")]
    [InlineData("STREAMS", "key1", "key2", "1-0")]
    public void XReadRejectsMissingOrUnbalancedStreams(params string[] args)
    {
        Assert.Throws<ArgumentException>(() => _factory.CreateCommand("XREAD", args.ToList()));
    }

    [Fact]
    public void XRangeDefaultsToUnboundedRange()
    {
        var command = Assert.IsType<XRangeCommand>(_factory.CreateCommand("XRANGE", ["events"]));

        Assert.Equal(new StreamReadRequest("events", "-"), command.StreamReadRequest);
        Assert.Equal("+", command.EndId);
        Assert.Null(command.Count);
    }

    [Fact]
    public void UnknownCommandIsRejected()
    {
        Assert.Throws<ArgumentException>(() => _factory.CreateCommand("UNKNOWN", []));
    }
}
