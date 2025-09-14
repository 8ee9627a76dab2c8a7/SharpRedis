using codecrafters_redis.src.Commands;
using codecrafters_redis.src.EventBus;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace codecrafters_redis.src.Services
{
    public class CommandBatchProcessor : IDisposable
    {
        private readonly ICommandQueue _queue;
        private readonly IRedisCommandService _commandProcessor;
        private readonly ICommandContextFactory _contextFactory;
        private readonly ILogger<CommandBatchProcessor>? _logger;
        private CancellationTokenSource? _cancellationTokenSource;
        private Task? _processingTask;

        public CommandBatchProcessor(
            ICommandQueue queue,
            IRedisCommandService commandProcessor,
            ICommandContextFactory contextFactory,
            ILogger<CommandBatchProcessor>? logger = null)
        {
            _queue = queue ?? throw new ArgumentNullException(nameof(queue));
            _commandProcessor = commandProcessor ?? throw new ArgumentNullException(nameof(commandProcessor));
            _contextFactory = contextFactory ?? throw new ArgumentNullException(nameof(contextFactory));
            _logger = logger;
        }

        public void Start()
        {
            if (_cancellationTokenSource != null)
                throw new InvalidOperationException("CommandBatchProcessor is already started");

            _cancellationTokenSource = new CancellationTokenSource();
            _processingTask = Task.Run(async () => await ProcessLoop(_cancellationTokenSource.Token));

            _logger?.LogInformation("CommandBatchProcessor started");
        }

        private async Task ProcessLoop(CancellationToken cancellationToken)
        {
            _logger?.LogDebug("CommandBatchProcessor processing loop started");

            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    var batch = await _queue.DequeueBatchAsync(cancellationToken);

                    if (batch == null || !batch.Any())
                        continue;

                    _logger?.LogDebug("Processing batch of {BatchSize} commands", batch.Count);

                    foreach (var item in batch)
                    {
                        try
                        {
                            Console.WriteLine($"[DEBUG] Processing command: {string.Join(" ", item.Command)}");

                            CommandContext context = item.IsFromClient
                                ? _contextFactory.CreateClientContext(item.Connection)
                                : _contextFactory.CreateReplicaContext(item.Connection);

                            await _commandProcessor.ProcessCommandAsync(item.Command, context, cancellationToken);

                            Console.WriteLine($"[DEBUG] Processed command: {string.Join(" ", item.Command)}");
                        }
                        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                        {
                            _logger?.LogDebug("Command processing cancelled");
                            break;
                        }
                        catch (Exception ex)
                        {
                            Console.WriteLine($"[ERROR] Error processing command {string.Join(" ", item.Command)}: {ex.Message}");
                            _logger?.LogError(ex, "Error processing command {Command}", string.Join(" ", item.Command));
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                Console.WriteLine("[DEBUG] CommandBatchProcessor stopped");
                _logger?.LogInformation("CommandBatchProcessor stopped normally");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] CommandBatchProcessor fatal error: {ex.Message}");
                _logger?.LogCritical(ex, "CommandBatchProcessor fatal error");
            }
        }

        public async Task StopAsync()
        {
            if (_cancellationTokenSource == null)
            {
                _logger?.LogWarning("CommandBatchProcessor stop requested but not running");
                return;
            }

            Console.WriteLine("[DEBUG] Stopping CommandBatchProcessor...");
            _logger?.LogInformation("Stopping CommandBatchProcessor...");

            _cancellationTokenSource.Cancel();

            if (_processingTask != null)
            {
                try
                {
                    await _processingTask;
                }
                catch (OperationCanceledException)
                {
                    // Expected when cancellation is requested
                }
            }

            _cancellationTokenSource.Dispose();
            _cancellationTokenSource = null;
            _processingTask = null;

            Console.WriteLine("[DEBUG] CommandBatchProcessor stopped");
            _logger?.LogInformation("CommandBatchProcessor stopped successfully");
        }

        public void Dispose()
        {
            StopAsync().GetAwaiter().GetResult();
        }
    }
}