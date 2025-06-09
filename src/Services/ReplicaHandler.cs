using codecrafters_redis.src.Commands;
using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.Protocol;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Services
{
    public class ReplicaHandler
    {
        private readonly CommandProcessor _commandProcessor;
        private readonly RedisConnection _connection;

        public ReplicaHandler(bool isReplica, RedisConnection connection, SimpleEventBus eventBus)
        {
            Console.WriteLine($"[TRACE] ReplicaHandler created with connection to: {connection.Socket.RemoteEndPoint}");
            _commandProcessor = new CommandProcessor(isReplica, eventBus);
            _connection = connection;
        }

        public async Task ProcessReplicaAsync()
        {
            var context = CommandContext.FromReplica(_connection.Socket);
            Console.WriteLine($"[DEBUG] Context replica: {context.IsFromClient}");

            try
            {
                // Attendre que la connexion se ferme naturellement
                while (_connection.IsConnected)
                {
                    await Task.Delay(1000); // Simple keep-alive
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] ReplicaHandler error: {ex.Message}");
            }

            Console.WriteLine($"[DEBUG] ReplicaHandler disconnected: {_connection.Socket.RemoteEndPoint}");
        }

        public async Task PropagateCommandAsync(string command, List<string> args)
        {
            Console.WriteLine($"[DEBUG] PropagateCommandAsync called: {command} {string.Join(" ", args)}");

            var fullCommand = new string[] { command }.Concat(args).ToArray();
            var respCommand = RespFormatter.FormatCommand(fullCommand);

            Console.WriteLine($"[DEBUG] RESP command: {respCommand}");
            Console.WriteLine($"[DEBUG] Connection IsConnected: {_connection.IsConnected}");
            Console.WriteLine($"[TRACE] Propagating to: {_connection.Socket.RemoteEndPoint}");

            try
            {
                await _connection.WriteResponseAsync(respCommand);
            }
            catch (ObjectDisposedException)
            {
                Console.WriteLine("Replica connection closed during propagation");
                // Peut-être notifier ReplicationManager pour UnregisterReplica ?
            }

            Console.WriteLine($"[DEBUG] Command sent to replica");
        }
    }
}
