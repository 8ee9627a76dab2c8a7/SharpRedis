using codecrafters_redis.src.Models;

namespace codecrafters_redis.Tests;

public class RedisConfigurationTests
{
    [Fact]
    public void DefaultsToMasterWithDefaultPortAndRdbPaths()
    {
        var config = new RedisConfiguration([]);

        Assert.False(config.IsReplica);
        Assert.Equal(6379, config.LocalPort);
        Assert.Equal(".", config.Dir);
        Assert.Equal("dump.rdb", config.DbFilename);
        Assert.Null(config.MasterHost);
        Assert.Null(config.MasterPort);
    }

    [Theory]
    [InlineData("1", 1)]
    [InlineData("65535", 65535)]
    public void AcceptsValidBoundaryPorts(string input, int expected)
    {
        Assert.Equal(expected, new RedisConfiguration(["--port", input]).LocalPort);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("65536")]
    [InlineData("-1")]
    [InlineData("abc")]
    public void RejectsInvalidPorts(string port)
    {
        Assert.Throws<ArgumentException>(() => new RedisConfiguration(["--port", port]));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ParsesReplicaOfInBothSupportedFormats(bool combined)
    {
        var args = combined
            ? new[] { "--port", "6380", "--replicaof", "localhost 6379" }
            : new[] { "--port", "6380", "--replicaof", "localhost", "6379" };
        var config = new RedisConfiguration(args);

        Assert.True(config.IsReplica);
        Assert.Equal("localhost", config.MasterHost);
        Assert.Equal(6379, config.MasterPort);
        Assert.Equal("localhost 6379", config.ReplicaOf);
    }

    [Fact]
    public void RejectsReplicaOnSameLocalhostPort()
    {
        Assert.Throws<ArgumentException>(() => RedisConfiguration.CreateReplica(6379, "localhost", 6379));
    }

    [Theory]
    [InlineData("--replicaof")]
    [InlineData("--port")]
    [InlineData("--dir")]
    public void RejectsMissingOptionValue(string option)
    {
        Assert.Throws<ArgumentException>(() => new RedisConfiguration([option]));
    }

    [Fact]
    public void UsesConfiguredRdbPaths()
    {
        var config = new RedisConfiguration(["--dir", "/data", "--dbfilename", "snapshot.rdb"]);

        Assert.Equal("/data", config.Dir);
        Assert.Equal("snapshot.rdb", config.DbFilename);
    }
}
