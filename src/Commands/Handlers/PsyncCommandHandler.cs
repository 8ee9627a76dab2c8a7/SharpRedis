using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Services;
using codecrafters_redis.src.ReplicationManager;

namespace codecrafters_redis.src.Commands.Handlers;

public class PsyncCommandHandler : ICommandHandler<PsyncCommand>
{
    private readonly ReplicationManager.ReplicationManager _replicationManager;
    private readonly IRedisCommandService _commandService;
    private readonly CommandContextFactory _contextFactory;

    public PsyncCommandHandler(
        ReplicationManager.ReplicationManager replicationManager,
        IRedisCommandService commandService,
        CommandContextFactory contextFactory)
    {
        _replicationManager = replicationManager;
        _commandService = commandService;
        _contextFactory = contextFactory;
    }
    public Task<string> HandleAsync(PsyncCommand command)
    {
        Console.WriteLine("[DEBUG] PsyncCommandHandler.HandleAsync started");

        if (string.IsNullOrEmpty(command.ReplicationId))
        {
            return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'PSYNC' command"));
        }

        if (!command.Context.IsFromClient)
        {
            return Task.FromResult(RespFormatter.Error("ERR PSYNC not allowed from replica"));
        }

        Console.WriteLine($"[DEBUG] About to create ReplicaHandler, Connection: {command.Context.RedisConnection?.ConnectionId}");

        try
        {
            var replicaHandler = new ReplicaHandler(command.Context.RedisConnection, _commandService, _contextFactory);
            Console.WriteLine("[DEBUG] ReplicaHandler created successfully");

            _replicationManager.RegisterReplica(replicaHandler);
            Console.WriteLine("[DEBUG] Replica registered successfully");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] Exception in PsyncCommandHandler: {ex.Message}");
            Console.WriteLine($"[ERROR] Stack trace: {ex.StackTrace}");
            throw;
        }

        string response = RespFormatter.SimpleString("FULLRESYNC 8371b4fb1155b71f4a04d3e1bc3e18c4a990aeeb 0");
        return Task.FromResult(response);
    }
}
