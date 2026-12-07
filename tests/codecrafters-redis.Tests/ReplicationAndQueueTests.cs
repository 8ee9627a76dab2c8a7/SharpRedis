using System.Net.Sockets;
using System.Buffers;
using System.Text;
using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.Commands.Handlers;
using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.EventBus.Events;
using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Replication;
using codecrafters_redis.src.ReplicationManager;
using codecrafters_redis.src.Services;
using codecrafters_redis.src.Transport;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.DependencyInjection;

namespace codecrafters_redis.Tests;

public class ReplicationAndQueueTests
{
    [Fact]
    public async Task ManagerAdvancesOffsetOnlyForClientEventsAndUnsubscribesOnDispose()
    {
        var bus = new SimpleEventBus(NullLogger<SimpleEventBus>.Instance);
        var state = new ReplicaState(NullLogger<ReplicaState>.Instance);
        using var manager = new ReplicationManager(bus, NullLogger<ReplicationManager>.Instance, state);
        var args = new List<string> { "key", "value" };

        await bus.PublishAsync(new CommandExecutedEvent { CommandName = "SET", Args = args, IsFromClient = false });
        Assert.Equal(0, state.GetOffset());
        await bus.PublishAsync(new CommandExecutedEvent { CommandName = "SET", Args = args, IsFromClient = true });
        Assert.Equal(Encoding.UTF8.GetByteCount(RespFormatter.FormatCommand("SET", "key", "value")), state.GetOffset());
        Assert.Equal(0, await manager.WaitForReplicasAsync(1, 100, state.GetOffset()));

        manager.Dispose();
        Assert.Equal(0, bus.SubscriberCount);
        Assert.True(manager.IsDisposed);
    }

    [Fact]
    public async Task QueuePreservesOrderAndHonorsCancellationWhenEmpty()
    {
        using var connection = new RedisConnection(new SocketTransport(
            new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp)));
        var queue = new CommandQueueService();
        var first = new CommandQueueItem(["PING"], connection, true);
        var second = new CommandQueueItem(["GET", "key"], connection, false);

        await queue.EnqueueBatchAsync([first, second], CancellationToken.None);
        var batch = await queue.DequeueBatchAsync(CancellationToken.None);
        Assert.Equal(new[] { first, second }, batch);

        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => queue.DequeueBatchAsync(cancelled.Token));
    }

    [Fact]
    public async Task BatchProcessorDispatchesCommandsAndRespondsOnlyToClient()
    {
        using var transport = new SocketTransport(new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp));
        using var connection = new RedisConnection(transport);
        await using var services = new ServiceCollection()
            .AddKeyedSingleton<ICommandHandler>("PING", new PingCommandHandler(NullLogger<PingCommandHandler>.Instance))
            .BuildServiceProvider();
        var dispatcher = new CommandDispatcher(new CommandFactory(), services, NullLogger<CommandDispatcher>.Instance);
        var queue = new CommandQueueService();
        using var processor = new CommandBatchProcessor(queue, dispatcher, NullLogger<CommandBatchProcessor>.Instance);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        await queue.EnqueueBatchAsync([
            new CommandQueueItem(["ping", "from-replica"], connection, false),
            new CommandQueueItem(["ping", "from-client"], connection, true)
        ], timeout.Token);
        await processor.StartAsync(timeout.Token);
        try
        {
            var read = await transport.SendReader.ReadAsync(timeout.Token);
            Assert.Equal("+from-client\r\n", Encoding.UTF8.GetString(read.Buffer.ToArray()));
            transport.SendReader.AdvanceTo(read.Buffer.End);
        }
        finally
        {
            await processor.StopAsync(timeout.Token);
        }
    }

    [Fact]
    public async Task RdbServiceWritesLengthPrefixedSnapshot()
    {
        using var transport = new SocketTransport(new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp));
        using var connection = new RedisConnection(transport);
        var service = new RdbService(NullLogger<RdbService>.Instance);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        await service.SendRdbFileAsync(connection, timeout.Token);
        var read = await transport.SendReader.ReadAsync(timeout.Token);
        var bytes = read.Buffer.ToArray();
        var endOfHeader = Array.IndexOf(bytes, (byte)'\n');
        Assert.True(endOfHeader > 0);
        var header = Encoding.ASCII.GetString(bytes, 0, endOfHeader + 1);
        Assert.StartsWith("$", header);
        Assert.EndsWith("\r\n", header);
        Assert.True(int.TryParse(header[1..^2], out var size));
        Assert.Equal(size, bytes.Length - endOfHeader - 1);
        Assert.Equal("REDIS0011", Encoding.ASCII.GetString(bytes, endOfHeader + 1, 9));
        transport.SendReader.AdvanceTo(read.Buffer.End);
    }
}
