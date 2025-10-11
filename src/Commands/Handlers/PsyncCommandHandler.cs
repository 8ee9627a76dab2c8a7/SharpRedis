using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Services;
using codecrafters_redis.src.Replication;
using System.Text;
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace codecrafters_redis.src.Commands.Handlers;

public class PsyncCommandHandler : ICommandHandler<PsyncCommand>
{
    private readonly ReplicationManager _replicationManager;
    private readonly IRedisCommandService _commandService;
    private readonly CommandContextFactory _contextFactory;
    private readonly RdbService _rdbService;
    private static readonly ConcurrentDictionary<string, byte> _processedConnections = new();
    private readonly ILogger<PsyncCommandHandler> _logger;

    public PsyncCommandHandler(
        ReplicationManager replicationManager,
        IRedisCommandService commandService,
        CommandContextFactory contextFactory,
        RdbService rdbService,
        ILogger<PsyncCommandHandler> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _replicationManager = replicationManager;
        _commandService = commandService;
        _contextFactory = contextFactory;
        _rdbService = rdbService;
    }

    public async Task<string> HandleAsync(PsyncCommand command)
    {
        _logger.LogDebug("[DEBUG] PsyncCommandHandler.HandleAsync started");

        if (!_processedConnections.TryAdd(command.Context.ConnectionId, 0))
        {
            _logger.LogDebug($"[DEBUG] PSYNC already processed for {command.Context.ConnectionId}, skipping");
            return null;
        }

        if (string.IsNullOrEmpty(command.ReplicationId))
        {
            return RespFormatter.Error("ERR wrong number of arguments for 'PSYNC' command");
        }

        if (_replicationManager.IsReplicaAlreadyRegistered(command.Context.ConnectionId))
        {
            _logger.LogDebug($"[DEBUG] Replica {command.Context.ConnectionId} already registered");
            return RespFormatter.SimpleString("FULLRESYNC 8371b4fb1155b71f4a04d3e1bc3e18c4a990aeeb 0");
        }

        if (!command.Context.IsFromClient)
        {
            return RespFormatter.Error("ERR PSYNC not allowed from replica");
        }

        _logger.LogDebug($"[DEBUG] About to create ReplicaHandler, Connection: {command.Context.RedisConnection?.ConnectionId}");

        try
        {
            var replicaHandler = new ReplicaHandler(
                command.Context.RedisConnection,
                _commandService,
                _contextFactory);

            _logger.LogDebug("[DEBUG] ReplicaHandler created successfully");

            string fullResyncResponse = "FULLRESYNC 8371b4fb1155b71f4a04d3e1bc3e18c4a990aeeb 0";
            var respMessage = RespFormatter.SimpleString(fullResyncResponse);
            byte[] psyncBytes = Encoding.UTF8.GetBytes(respMessage);

            await command.Context.RedisConnection.SendRawDataAsync(psyncBytes);
            _logger.LogDebug("[DEBUG] FULLRESYNC response sent");

            await _rdbService.SendRdbFileAsync(command.Context.RedisConnection, CancellationToken.None);
            //Console.WriteLine("RDB file sent (88 bytes)");

            _replicationManager.RegisterReplica(replicaHandler);
            _logger.LogDebug("[DEBUG] Replica registered successfully");

            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError($"[ERROR] Exception in PsyncCommandHandler: {ex.Message}");
            _logger.LogError($"[ERROR] Stack trace: {ex.StackTrace}");

            // En cas d'erreur, retourner une erreur RESP
            return RespFormatter.Error($"ERR {ex.Message}");
        }
    }
}