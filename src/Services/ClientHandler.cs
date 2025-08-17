using codecrafters_redis.src.Commands;
using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.Transport;
using System.Net.Sockets;

namespace codecrafters_redis.src.Services
{
    public class ClientHandler
    {
        private readonly CommandProcessor _commandProcessor;
        private readonly RdbService _rdbService;
        private readonly CommandContextFactory _factory;
        private readonly IServiceProvider? _serviceProvider;

        public ClientHandler(bool isReplica, SimpleEventBus eventBus, IServiceProvider? serviceProvider = null)
        {
            _serviceProvider = serviceProvider;
            Console.WriteLine($"[DEBUG] RedisServer constructor - ServiceProvider is null: {serviceProvider == null}");
            _commandProcessor = new CommandProcessor(isReplica, eventBus, _serviceProvider);
            _rdbService = new RdbService();
            _factory = new CommandContextFactory();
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
                Console.WriteLine($"[DEBUG] ClientHandler started for connection {connection.ConnectionId}");

                while (connection.IsConnected && !cancellationToken.IsCancellationRequested)
                {
                    Console.WriteLine($"[DEBUG] Waiting for command from {connection.ConnectionId}...");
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

                    Console.WriteLine($"[DEBUG] Received command: {string.Join(" ", command ?? new List<string> { "NULL" })} from {connection.ConnectionId}");

                    var response = await _commandProcessor.ProcessCommandAsync(command, context, cancellationToken);

                    Console.WriteLine($"[DEBUG] Response: '{response}' for {connection.ConnectionId}");

                    bool isPsyncCommand = command.Count > 0 &&
                                         command[0].Equals("PSYNC", StringComparison.OrdinalIgnoreCase);

                    if (!string.IsNullOrEmpty(response))
                    {
                        await connection.WriteResponseAsync(response, cancellationToken);
                    }

                    if (isPsyncCommand)
                    {
                        await _rdbService.SendRdbFileAsync(connection, cancellationToken);
                        return true;
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                Console.WriteLine($"ClientHandler cancelled for connection {connection.ConnectionId}");
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"ClientHandler error: {ex.Message}");
            }
            return false;
        }

        public async Task<bool> ProcessSingleCommandAsync(RedisConnection connection, CancellationToken cancellationToken)
        {
            try
            {
                if (!connection.IsConnected || cancellationToken.IsCancellationRequested)
                    return false;

                Console.WriteLine($"[DEBUG] Waiting for single command from {connection.ConnectionId}...");

                var context = _factory.CreateClientContext(connection);
                var command = await connection.ReadCommandAsync(cancellationToken);

                if (command == null || command.Count == 0)
                {
                    Console.WriteLine($"[DEBUG] No command received from {connection.ConnectionId}, closing");
                    return false; // Connexion fermée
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

                Console.WriteLine($"[DEBUG] Received single command: {string.Join(" ", command)} from {connection.ConnectionId}");

                var response = await _commandProcessor.ProcessCommandAsync(command, context, cancellationToken);
                Console.WriteLine($"[DEBUG] Response: '{response}' for {connection.ConnectionId}");

                bool isPsyncCommand = command.Count > 0 &&
                                     command[0].Equals("PSYNC", StringComparison.OrdinalIgnoreCase);

                if (!string.IsNullOrEmpty(response))
                {
                    await connection.WriteResponseAsync(response, cancellationToken);
                }

                if (isPsyncCommand)
                {
                    await _rdbService.SendRdbFileAsync(connection, cancellationToken);
                    return false;
                }

                return connection.IsConnected;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                Console.WriteLine($"ClientHandler cancelled for connection {connection.ConnectionId}");
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"ClientHandler error: {ex.Message}");
                return false;
            }
        }
    }
}
