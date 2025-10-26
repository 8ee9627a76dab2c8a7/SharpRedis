using codecrafters_redis.src.Application;
using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Protocol;
using Microsoft.Extensions.Logging;

namespace codecrafters_redis.src.Services;

public class ReplicaHandler : IDisposable
{
    private readonly RedisConnection _connection;
    private readonly ICommandDispatcher _dispatcher;
    private readonly ILogger<ReplicaHandler> _logger;
    private volatile bool _disposed = false;
    public string ConnectionId => _connection.ConnectionId;

    public ReplicaHandler(
        RedisConnection connection,
        ICommandDispatcher dispatcher,
        ILogger<ReplicaHandler> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
    }

    public bool IsConnected => !_disposed && _connection.IsConnected;

    public async Task<bool> ProcessReplicaAsync(CancellationToken cancellationToken = default)
    {

        try
        {
            while (!cancellationToken.IsCancellationRequested && _connection.IsConnected)
            {
                var command = await _connection.ReadCommandAsync(cancellationToken);

                if (command == null || command.Count == 0)
                {
                    _logger.LogDebug("[DEBUG] No command from master, connection likely closed");
                    break;
                }

                _logger.LogDebug($"[DEBUG] Replica received command from master: {string.Join(" ", command)}");

                var context = CommandExecutionContext.ForReplica(_connection);

                var commandType = command[0].ToUpper();
                var args = command.Skip(1).ToList();

                var response = await _dispatcher.DispatchAsync(
                    commandType,
                    args,
                    context,
                    cancellationToken);

                _logger.LogDebug("Replica processed command: {Command}",
                    string.Join(" ", command));
            }

            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogError($"[DEBUG] ReplicaHandler cancelled for {_connection.ConnectionId}");
            return false;
        }
        catch (Exception ex)
        {
            _logger.LogError($"[ERROR] ReplicaHandler error: {ex.Message}");
            return false;
        }
        finally
        {
            _logger.LogDebug($"[DEBUG] ReplicaHandler disconnected: {_connection.ConnectionId}");
        }
    }

    public async Task PropagateCommandAsync(string command, List<string> args, CancellationToken cancellationToken)
    {
        if (_disposed)
        {
            _logger.LogDebug("[DEBUG] ReplicaHandler disposed, skipping propagation");
            return;
        }

        _logger.LogDebug($"[DEBUG] PropagateCommandAsync called: {command} {string.Join(" ", args)}");

        var fullCommand = new string[] { command }.Concat(args).ToArray();
        var respCommand = RespFormatter.FormatCommand(fullCommand);

        _logger.LogDebug($"[DEBUG] RESP command: {respCommand}");
        _logger.LogDebug($"[DEBUG] Connection IsConnected: {_connection.IsConnected}");
        _logger.LogDebug($"[TRACE] Propagating to: {_connection.ConnectionId}");

        try
        {
            await _connection.WriteResponseAsync(respCommand, cancellationToken);
            _logger.LogDebug($"[DEBUG] Command sent to replica");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogError($"[DEBUG] ReplicaHandler cancelled for {_connection.ConnectionId}");
        }
        catch (ObjectDisposedException)
        {
            _logger.LogError("[WARNING] Replica connection closed during propagation");
            Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogError($"[ERROR] Error propagating command to replica {_connection.ConnectionId}: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _logger.LogDebug($"[DEBUG] Disposing ReplicaHandler {_connection.ConnectionId}");

        try
        {
            _connection?.Dispose();
        }
        catch (Exception ex)
        {
            _logger.LogError($"[ERROR] Error disposing ReplicaHandler: {ex.Message}");
        }
    }
}