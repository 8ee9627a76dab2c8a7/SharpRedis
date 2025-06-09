using codecrafters_redis.src.Commands;
using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.Protocol;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO.Pipelines;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Services
{
    public class ClientHandler
    {
        private readonly CommandProcessor _commandProcessor;
        private readonly RdbService _rdbService;

        public ClientHandler(bool isReplica, SimpleEventBus eventBus)
        {
            _commandProcessor = new CommandProcessor(isReplica, eventBus);
            _rdbService = new RdbService();
        }

        public async Task<bool> ProcessClientAsync(Socket socket)
        {
            var connection = new RedisConnection(socket);
            return await ProcessClientAsync(connection);
        }

        public async Task<bool> ProcessClientAsync(RedisConnection connection)
        {
            connection.Start();

            try
            {
                while (connection.IsConnected)
                {
                    var context = CommandContext.FromClient(connection.Socket);
                    var command = await connection.ReadCommandAsync();
                    var response = await _commandProcessor.ProcessCommandAsync(command, context);

                    bool isPsyncCommand = command.Count > 0 &&
                                         command[0].Equals("PSYNC", StringComparison.OrdinalIgnoreCase);

                    if (!string.IsNullOrEmpty(response))
                    {
                        await connection.WriteResponseAsync(response);
                    }

                    if (isPsyncCommand)
                    {
                        await _rdbService.SendRdbFileAsync(connection);

                        // transition to ReplicaHandler
                        return true; 
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"ClientHandler error: {ex.Message}");
            }

            return false;
        }
    }
}
