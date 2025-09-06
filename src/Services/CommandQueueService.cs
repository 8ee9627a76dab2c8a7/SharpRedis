using codecrafters_redis.src.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Channels;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Services
{
    public class CommandQueueService : ICommandQueue
    {
        private static CommandQueueService? _instance;

        public static CommandQueueService Instance => _instance ??= new CommandQueueService();

        private readonly Channel<CommandWithContext> _channel;

        private CommandQueueService() 
        {
            _channel = Channel.CreateUnbounded<CommandWithContext>();
        }

        public async Task EnqueueBatchAsync(IEnumerable<CommandWithContext> commands, 
                                            CancellationToken cancellationToken)
        {
            foreach (var command in commands)
            {
                await _channel.Writer.WriteAsync(command);
            }
        }

        public async Task<List<CommandWithContext>> DequeueBatchAsync(CancellationToken cancellationToken)
        {
            var batch = new List<CommandWithContext>();

            var firstCommand = await _channel.Reader.ReadAsync();
            batch.Add(firstCommand);

            while (_channel.Reader.TryRead(out var nextCommand))
            {
                batch.Add(nextCommand);
            }

            return batch;
        }
    }
}
