using codecrafters_redis.src.Commands;
using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.Protocol;

namespace codecrafters_redis.src.Services
{
    public class ReplicaHandler
    {
        private readonly CommandProcessor _commandProcessor;
        private readonly RedisConnection _connection;
        private readonly CommandContextFactory _factory;
        private volatile bool _disposed = false;
        private readonly IServiceProvider? _serviceProvider;

        public ReplicaHandler(bool isReplica, RedisConnection connection, SimpleEventBus eventBus, IServiceProvider? serviceProvider)
        {
            Console.WriteLine($"[TRACE] ReplicaHandler created with connection to: {connection.ConnectionId}");
            _serviceProvider = serviceProvider;
            _commandProcessor = new CommandProcessor(isReplica, eventBus, _serviceProvider);
            _factory = new CommandContextFactory();
            _connection = connection;
            
        }

        public bool IsConnected => !_disposed && _connection.IsConnected;

        public async Task<bool> ProcessReplicaAsync(CancellationToken cancellationToken = default)
        {
            var context = _factory.CreateClientContext(_connection);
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
            Console.WriteLine($"[DEBUG] PropagateCommandAsync called: {command} {string.Join(" ", args)}");

            var fullCommand = new string[] { command }.Concat(args).ToArray();
            var respCommand = RespFormatter.FormatCommand(fullCommand);

            Console.WriteLine($"[DEBUG] RESP command: {respCommand}");
            Console.WriteLine($"[DEBUG] Connection IsConnected: {_connection.IsConnected}");
            Console.WriteLine($"[TRACE] Propagating to: {_connection.ConnectionId}");

            try
            {
                await _connection.WriteResponseAsync(respCommand, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                Console.WriteLine($"[DEBUG] ReplicaHandler cancelled for {_connection.ConnectionId}");
            }
            catch (ObjectDisposedException)
            {
                Console.WriteLine("Replica connection closed during propagation");
                // Peut-être notifier ReplicationManager pour UnregisterReplica ?
            }

            Console.WriteLine($"[DEBUG] Command sent to replica");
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
