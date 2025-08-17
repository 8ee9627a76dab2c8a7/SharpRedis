using codecrafters_redis.src.Commands;
using codecrafters_redis.src.EventBus;

namespace codecrafters_redis.src.Services
{
    public class CommandBatchProcessor
    {
        private readonly ICommandQueue _queue;
        private SimpleEventBus? _eventBus;
        private ICommandContextFactory _contextFactory;
        private CancellationTokenSource? _cancellationTokenSource;

        public void Start()
        {
            _cancellationTokenSource = new CancellationTokenSource();
            _ = Task.Run(async () => await ProcessLoop(_cancellationTokenSource.Token));
        }

        private async Task ProcessLoop(CancellationToken cancellationToken)
        {
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    var batch = await _queue.DequeueBatchAsync(cancellationToken);

                    foreach (var item in batch)
                    {
                        Console.WriteLine($"[DEBUG] Processing command: {string.Join(" ", item.Command)}");

                        CommandContext context = item.IsFromClient
                            ? _contextFactory.CreateClientContext(item.Connection)
                            : _contextFactory.CreateReplicaContext(item.Connection);

                        var processor = new CommandProcessor(true, _eventBus);
                        await processor.ProcessCommandAsync(item.Command, context, cancellationToken);

                        Console.WriteLine($"[DEBUG] Processed command: {string.Join(" ", item.Command)}");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("[DEBUG] CommandBatchProcessor stopped");
            }
        }
    }
}
