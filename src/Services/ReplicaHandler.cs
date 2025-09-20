using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Protocol;

namespace codecrafters_redis.src.Services
{
    public class ReplicaHandler : IDisposable
    {
        private readonly RedisConnection _connection;
        private readonly IRedisCommandService _commandProcessor;
        private readonly CommandContextFactory _factory;
        private volatile bool _disposed = false;
        public string ConnectionId => _connection.ConnectionId;

        public ReplicaHandler(
            RedisConnection connection,
            IRedisCommandService commandProcessor,
            CommandContextFactory factory)
        {
            _connection = connection ?? throw new ArgumentNullException(nameof(connection));
            _commandProcessor = commandProcessor ?? throw new ArgumentNullException(nameof(commandProcessor));
            _factory = factory ?? throw new ArgumentNullException(nameof(factory));

            Console.WriteLine($"[TRACE] ReplicaHandler created with connection to: {connection.ConnectionId}");
        }

        public bool IsConnected => !_disposed && _connection.IsConnected;

        public async Task<bool> ProcessReplicaAsync(CancellationToken cancellationToken = default)
        {
            var context = _factory.CreateReplicaContext(_connection);
            Console.WriteLine($"[DEBUG] Context replica: {context.IsFromClient}");

            try
            {
                while (!cancellationToken.IsCancellationRequested && _connection.IsConnected)
                {
                    var command = await _connection.ReadCommandAsync(cancellationToken);

                    if (command == null || command.Count == 0)
                    {
                        Console.WriteLine("[DEBUG] No command from master, connection likely closed");
                        break;
                    }

                    Console.WriteLine($"[DEBUG] Replica received command from master: {string.Join(" ", command)}");

                    var response = await _commandProcessor.ProcessCommandAsync(command, context, cancellationToken);

                    Console.WriteLine($"[DEBUG] Replica processed command: {string.Join(" ", command)}");
                }

                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                Console.WriteLine($"[DEBUG] ReplicaHandler cancelled for {_connection.ConnectionId}");
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] ReplicaHandler error: {ex.Message}");
                return false;
            }
            finally
            {
                Console.WriteLine($"[DEBUG] ReplicaHandler disconnected: {_connection.ConnectionId}");
            }
        }

        public async Task PropagateCommandAsync(string command, List<string> args, CancellationToken cancellationToken)
        {
            if (_disposed)
            {
                Console.WriteLine("[DEBUG] ReplicaHandler disposed, skipping propagation");
                return;
            }

            Console.WriteLine($"[DEBUG] PropagateCommandAsync called: {command} {string.Join(" ", args)}");

            var fullCommand = new string[] { command }.Concat(args).ToArray();
            var respCommand = RespFormatter.FormatCommand(fullCommand);

            Console.WriteLine($"[DEBUG] RESP command: {respCommand}");
            Console.WriteLine($"[DEBUG] Connection IsConnected: {_connection.IsConnected}");
            Console.WriteLine($"[TRACE] Propagating to: {_connection.ConnectionId}");

            try
            {
                await _connection.WriteResponseAsync(respCommand, cancellationToken);
                Console.WriteLine($"[DEBUG] Command sent to replica");
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                Console.WriteLine($"[DEBUG] ReplicaHandler cancelled for {_connection.ConnectionId}");
            }
            catch (ObjectDisposedException)
            {
                Console.WriteLine("[WARNING] Replica connection closed during propagation");
                Dispose();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Error propagating command to replica {_connection.ConnectionId}: {ex.Message}");
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Console.WriteLine($"[DEBUG] Disposing ReplicaHandler {_connection.ConnectionId}");

            try
            {
                _connection?.Dispose();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Error disposing ReplicaHandler: {ex.Message}");
            }
        }
    }
}