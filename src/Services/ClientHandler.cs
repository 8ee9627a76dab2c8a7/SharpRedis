using codecrafters_redis.src.Commands;
using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.Transport;
using Microsoft.Extensions.Logging;
using System.Net.Sockets;

namespace codecrafters_redis.src.Services
{
    public class ClientHandler
    {
        private readonly IRedisCommandService _commandProcessor;
        private readonly RdbService _rdbService;
        private readonly CommandContextFactory _factory;
        private readonly ILogger<ClientHandler> _logger;

        public ClientHandler(IRedisCommandService commandProcessor,
            RdbService rdbService,
            CommandContextFactory factory, 
            ILogger<ClientHandler> logger)
        {
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
            _commandProcessor = commandProcessor ?? throw new ArgumentNullException(nameof(commandProcessor));
            _rdbService = rdbService ?? throw new ArgumentNullException(nameof(rdbService));
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        }

        public async Task<bool> ProcessClientAsync(Socket socket, CancellationToken cancellationToken)
        {
            var transport = new SocketTransport(socket);
            var connection = new RedisConnection(transport);
            return await ProcessClientAsync(connection, cancellationToken);
        }

        public async Task<bool> ProcessClientAsync(RedisConnection connection, CancellationToken cancellationToken)
        {
            try
            {
                _logger?.LogDebug($"[DEBUG] ClientHandler started for connection {connection.ConnectionId}");

                while (connection.IsConnected && !cancellationToken.IsCancellationRequested)
                {
                    _logger?.LogDebug($"[DEBUG] Waiting for command from {connection.ConnectionId}...");
                    var context = _factory.CreateClientContext(connection);

                    var command = await connection.ReadCommandAsync(cancellationToken);

                    var commandWithContext = new CommandWithContext
                    {
                        Command = command,
                        Connection = connection,
                        IsFromClient = true
                    };

                    await CommandQueueService.Instance.EnqueueBatchAsync(
                        new List<CommandWithContext> { commandWithContext },
                        cancellationToken);

                    _logger?.LogDebug($"[DEBUG] Received command: {string.Join(" ", command ?? new List<string> { "NULL" })} from {connection.ConnectionId}");
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _logger?.LogError($"ClientHandler cancelled for connection {connection.ConnectionId}");
                return false;
            }
            catch (Exception ex)
            {
                _logger?.LogError($"ClientHandler error: {ex.Message}");
            }
            return false;
        }

        public async Task<bool> ProcessSingleCommandAsync(RedisConnection connection, CancellationToken cancellationToken)
        {
            try
            {
                if (!connection.IsConnected || cancellationToken.IsCancellationRequested)
                    return false;

                _logger?.LogDebug($"[DEBUG] Waiting for single command from {connection.ConnectionId}...");

                var context = _factory.CreateClientContext(connection);
                var command = await connection.ReadCommandAsync(cancellationToken);

                if (command == null || command.Count == 0)
                {
                    _logger?.LogDebug($"[DEBUG] No command received from {connection.ConnectionId}, closing");
                    return false;
                }

                var commandWithContext = new CommandWithContext
                {
                    Command = command,
                    Connection = connection,
                    IsFromClient = true
                };

                await CommandQueueService.Instance.EnqueueBatchAsync(
                    new List<CommandWithContext> { commandWithContext },
                    cancellationToken);

                _logger?.LogDebug($"[DEBUG] Received single command: {string.Join(" ", command)} from {connection.ConnectionId}");
                return connection.IsConnected;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _logger?.LogError($"ClientHandler cancelled for connection {connection.ConnectionId}");
                return false;
            }
            catch (Exception ex)
            {
                _logger?.LogError($"ClientHandler error: {ex.Message}");
                return false;
            }
        }
    }
}
