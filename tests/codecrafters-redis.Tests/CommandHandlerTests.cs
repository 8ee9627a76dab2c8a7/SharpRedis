using System.Collections.Immutable;
using System.Net.Sockets;
using codecrafters_redis.src.Application;
using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.Commands.Handlers;
using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.EventBus.Events;
using codecrafters_redis.src.Models;
using codecrafters_redis.src.Storage;
using codecrafters_redis.src.Storage.Stream;
using codecrafters_redis.src.Transport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace codecrafters_redis.Tests;

public class CommandHandlerTests : IDisposable
{
    private readonly RedisConnection _connection = new(new SocketTransport(
        new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)));
    private readonly InMemoryStorage _storage = new(new RedisConfiguration(
        ["--dir", Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString())]));
    private readonly SimpleEventBus _eventBus = new(NullLogger<SimpleEventBus>.Instance);

    private CommandExecutionContext Client => CommandExecutionContext.ForClient(_connection);
    private CommandExecutionContext Replica => CommandExecutionContext.ForReplica(_connection);
    private static ImmutableDictionary<string, string> Fields =>
        ImmutableDictionary<string, string>.Empty.Add("temperature", "95");

    [Fact]
    public async Task SetFromClientStoresValueAndPublishesReplicationEvent()
    {
        CommandExecutedEvent? published = null;
        _eventBus.Subscribe(value =>
        {
            published = Assert.IsType<CommandExecutedEvent>(value);
            return Task.CompletedTask;
        });
        var handler = new SetCommandHandler(_eventBus, _storage, NullLogger<SetCommandHandler>.Instance);

        var response = await handler.HandleAsync(new SetCommand { Key = "key", Value = "value" }, Client);

        Assert.Equal("+OK\r\n", response);
        Assert.Equal("value", _storage.Get("key"));
        Assert.NotNull(published);
        Assert.Equal("SET", published.CommandName);
        Assert.Equal(new[] { "key", "value" }, published.Args);
        Assert.True(published.IsFromClient);
    }

    [Fact]
    public async Task SetFromReplicaStoresValueWithoutRepublishing()
    {
        var deliveries = 0;
        _eventBus.Subscribe(_ => { deliveries++; return Task.CompletedTask; });
        var handler = new SetCommandHandler(_eventBus, _storage, NullLogger<SetCommandHandler>.Instance);

        await handler.HandleAsync(new SetCommand { Key = "key", Value = "value" }, Replica);

        Assert.Equal("value", _storage.Get("key"));
        Assert.Equal(0, deliveries);
    }

    [Fact]
    public async Task SetReplicatesExpiryAsMilliseconds()
    {
        CommandExecutedEvent? published = null;
        _eventBus.Subscribe(value =>
        {
            published = Assert.IsType<CommandExecutedEvent>(value);
            return Task.CompletedTask;
        });
        var handler = new SetCommandHandler(_eventBus, _storage, NullLogger<SetCommandHandler>.Instance);

        await handler.HandleAsync(new SetCommand { Key = "key", Value = "value", ExpiryMs = TimeSpan.FromMilliseconds(250) }, Client);

        Assert.NotNull(published);
        Assert.Equal(new[] { "key", "value", "PX", "250" }, published.Args);
    }

    [Fact]
    public async Task SetRejectsMissingKeyWithoutWritingOrPublishing()
    {
        var deliveries = 0;
        _eventBus.Subscribe(_ => { deliveries++; return Task.CompletedTask; });
        var handler = new SetCommandHandler(_eventBus, _storage, NullLogger<SetCommandHandler>.Instance);

        var response = await handler.HandleAsync(new SetCommand { Key = "", Value = "value" }, Client);

        Assert.Equal("-ERR wrong number of arguments for 'set' command\r\n", response);
        Assert.Empty(_storage.GetAllKeys());
        Assert.Equal(0, deliveries);
    }

    [Fact]
    public async Task GetDistinguishesMissingAndExistingKeys()
    {
        var handler = new GetCommandHandler(NullLogger<GetCommandHandler>.Instance, _storage);
        _storage.Set("key", "value", null);

        Assert.Equal("$5\r\nvalue\r\n", await handler.HandleAsync(new GetCommand { Key = "key" }, Client));
        Assert.Equal("$-1\r\n", await handler.HandleAsync(new GetCommand { Key = "missing" }, Client));
        Assert.Equal("-ERR wrong number of arguments for 'get' command\r\n",
            await handler.HandleAsync(new GetCommand { Key = "" }, Client));
    }

    [Fact]
    public async Task TypeReflectsMissingStringAndStream()
    {
        var handler = new TypeCommandHandler(_storage, NullLogger<TypeCommandHandler>.Instance);
        _storage.Set("string", "value", null);
        _storage.GetOrCreateStream("stream");

        Assert.Equal("+none\r\n", await handler.HandleAsync(new TypeCommand { Key = "missing" }, Client));
        Assert.Equal("+string\r\n", await handler.HandleAsync(new TypeCommand { Key = "string" }, Client));
        Assert.Equal("+stream\r\n", await handler.HandleAsync(new TypeCommand { Key = "stream" }, Client));
    }

    [Fact]
    public async Task KeysFiltersByPattern()
    {
        var handler = new KeysCommandHandler(_storage, NullLogger<KeysCommandHandler>.Instance);
        _storage.Set("user:1", "value", null);
        _storage.Set("other:1", "value", null);

        var response = await handler.HandleAsync(new KeysCommand { Pattern = "user:*" }, Client);

        Assert.Equal("*1\r\n$6\r\nuser:1\r\n", response);
    }

    [Theory]
    [InlineData("user:?", "user:1", true)]
    [InlineData("user:?", "user:12", false)]
    [InlineData("user:[0-9]", "user:5", true)]
    [InlineData("user:[^0-9]", "user:5", false)]
    [InlineData(@"user:\?", "user:?", true)]
    [InlineData(@"user:\?", "user:1", false)]
    [InlineData(@"user:\*", "user:*", true)]
    [InlineData("*", "é", true)]
    [InlineData("?", "é", false)]
    [InlineData("??", "é", true)]
    public async Task KeysUsesRedisGlobPatterns(string pattern, string key, bool expectedMatch)
    {
        var handler = new KeysCommandHandler(_storage, NullLogger<KeysCommandHandler>.Instance);
        _storage.Set(key, "value", null);

        var response = await handler.HandleAsync(new KeysCommand { Pattern = pattern }, Client);

        var expected = expectedMatch
            ? $"*1\r\n${System.Text.Encoding.UTF8.GetByteCount(key)}\r\n{key}\r\n"
            : "*0\r\n";
        Assert.Equal(expected, response);
    }

    [Fact]
    public async Task XAddRejectsZeroAndDuplicateIdsAndRangeReturnsAcceptedEntry()
    {
        var add = new XAddCommandHandler(_storage, NullLogger<XAddCommandHandler>.Instance);
        var range = new XRangeCommandHandler(_storage, NullLogger<XRangeCommandHandler>.Instance);
        XAddCommand Command(string id) => new() { StreamKey = "events", EntryId = id, FieldValues = ["field", "value"] };

        Assert.Equal("-ERR The ID specified in XADD must be greater than 0-0\r\n", await add.HandleAsync(Command("0-0"), Client));
        Assert.Equal("$3\r\n1-0\r\n", await add.HandleAsync(Command("1-0"), Client));
        Assert.Equal("-ERR The ID specified in XADD is equal or smaller than the target stream top item\r\n",
            await add.HandleAsync(Command("1-0"), Client));
        Assert.Equal("*1\r\n*2\r\n$3\r\n1-0\r\n*2\r\n$5\r\nfield\r\n$5\r\nvalue\r\n",
            await range.HandleAsync(new XRangeCommand { StreamReadRequest = new("events", "1-0"), EndId = "1-0" }, Client));
    }

    [Fact]
    public async Task XReadReturnsEntriesStrictlyAfterRequestedId()
    {
        var add = new XAddCommandHandler(_storage, NullLogger<XAddCommandHandler>.Instance);
        var read = new XReadCommandHandler(_storage, NullLogger<XReadCommandHandler>.Instance);
        foreach (var id in new[] { "1-0", "2-0" })
        {
            await add.HandleAsync(new XAddCommand { StreamKey = "events", EntryId = id, FieldValues = ["field", "value"] }, Client);
        }

        var response = await read.HandleAsync(new XReadCommand { Streams = [new("events", "1-0")] }, Client);

        Assert.Equal("*1\r\n*2\r\n$6\r\nevents\r\n*1\r\n*2\r\n$3\r\n2-0\r\n*2\r\n$5\r\nfield\r\n$5\r\nvalue\r\n", response);
    }

    [Fact]
    public async Task XReadReturnsNullArrayWhenNothingIsNew()
    {
        _storage.GetOrCreateStream("s").TryAddEntry(new StreamEntryId(0, 1), Fields);
        var read = new XReadCommandHandler(_storage, NullLogger<XReadCommandHandler>.Instance);

        Assert.Equal("*-1\r\n",
            await read.HandleAsync(new XReadCommand { Streams = [new("s", "0-1")] }, Client));
    }

    [Fact]
    public async Task XReadSkipsStreamsWithoutNewEntries()
    {
        _storage.GetOrCreateStream("old").TryAddEntry(new StreamEntryId(0, 1), Fields);
        _storage.GetOrCreateStream("new").TryAddEntry(new StreamEntryId(0, 2), Fields);
        var read = new XReadCommandHandler(_storage, NullLogger<XReadCommandHandler>.Instance);

        var response = await read.HandleAsync(
            new XReadCommand { Streams = [new("old", "0-1"), new("new", "0-1")] }, Client);

        Assert.StartsWith("*1\r\n*2\r\n$3\r\nnew\r\n", response);
    }

    [Fact]
    public async Task PingEchoAndInfoProduceResponses()
    {
        var ping = new PingCommandHandler(NullLogger<PingCommandHandler>.Instance);
        var echo = new EchoCommandHandler(NullLogger<EchoCommandHandler>.Instance);
        var info = new InfoCommandHandler(RedisConfiguration.CreateReplica(6380, "localhost", 6379),
            NullLogger<InfoCommandHandler>.Instance);

        Assert.Equal("+hello\r\n", await ping.HandleAsync(new PingCommand { Message = "hello" }, Client));
        Assert.Equal("$5\r\nhello\r\n", await echo.HandleAsync(new EchoCommand { Message = "hello" }, Client));
        Assert.Equal("-ERR wrong number of arguments for 'echo' command\r\n",
            await echo.HandleAsync(new EchoCommand { Message = "" }, Client));
        Assert.Contains("role:slave", await info.HandleAsync(new InfoCommand { Section = "replication" }, Client));
    }

    [Fact]
    public async Task ConfigGetAndReplConfValidateSubcommands()
    {
        var config = new ConfigGetCommandHandler(NullLogger<ConfigGetCommandHandler>.Instance,
            new RedisConfiguration(["--dir", "/data"]));
        var replConf = new ReplConfHandler();

        Assert.Equal("*2\r\n$3\r\ndir\r\n$5\r\n/data\r\n",
            await config.HandleAsync(new ConfigGetCommand { SubCommand = "get", Parameter = "dir" }, Client));
        Assert.Equal("*0\r\n",
            await config.HandleAsync(new ConfigGetCommand { SubCommand = "GET", Parameter = "unknown" }, Client));
        Assert.Equal("-ERR supposed to be 'GET' SubCommand\r\n",
            await config.HandleAsync(new ConfigGetCommand { SubCommand = "SET", Parameter = "dir" }, Client));
        Assert.Equal("*3\r\n$8\r\nREPLCONF\r\n$3\r\nACK\r\n$1\r\n0\r\n",
            await replConf.HandleAsync(new ReplConfCommand { SubCommand = "getack", Value = "*" }, Client));
    }

    [Fact]
    public async Task DispatcherUsesRegisteredHandlerAndRejectsMissingHandler()
    {
        var services = new ServiceCollection()
            .AddKeyedSingleton<ICommandHandler>("PING", new PingCommandHandler(NullLogger<PingCommandHandler>.Instance))
            .BuildServiceProvider();
        await using (services)
        {
            var dispatcher = new CommandDispatcher(new CommandFactory(), services, NullLogger<CommandDispatcher>.Instance);
            Assert.Equal("+PONG\r\n", await dispatcher.DispatchAsync("PING", [], Client));
            await Assert.ThrowsAsync<InvalidOperationException>(() => dispatcher.DispatchAsync("GET", ["key"], Client));
        }
    }

    public void Dispose()
    {
        _connection.Dispose();
        _storage.Dispose();
    }
}
