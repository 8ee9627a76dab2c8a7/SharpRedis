using codecrafters_redis.src.Application;
using codecrafters_redis.src.Commands;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Text;

namespace codecrafters_redis.src.Services
{
    public class CommandBatchProcessor : BackgroundService
    {
        private readonly ICommandQueue _queue;
        private readonly ICommandDispatcher _dispatcher;
        private readonly ILogger<CommandBatchProcessor> _logger;

        public CommandBatchProcessor(
            ICommandQueue queue,
            ICommandDispatcher dispatcher,
            ILogger<CommandBatchProcessor> logger)
        {
            _queue = queue ?? throw new ArgumentNullException(nameof(queue));
            _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
            _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogDebug("CommandBatchProcessor processing loop started");

            try
            {
                while (!stoppingToken.IsCancellationRequested)
                {
                    var batch = await _queue.DequeueBatchAsync(stoppingToken);

                    if (batch.Count == 0)
                        continue;

                    _logger.LogDebug("Processing batch of {BatchSize} commands", batch.Count);

                    foreach (var item in batch)
                    {
                        Task execution = RunCommandAsync(item, stoppingToken);
                        if (! IsBlockingRead(item))
                        {
                            await execution;
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
                _logger.LogInformation("CommandBatchProcessor stopped normally");
            }
            catch (Exception ex)
            {
                _logger.LogCritical(ex, "CommandBatchProcessor fatal error");
                throw;
            }
        }

        private async Task<bool> RunCommandAsync(CommandQueueItem item, CancellationToken stoppingToken)
        {
            try
            {
                var context = item.IsFromClient
                   ? CommandExecutionContext.ForClient(item.Connection)
                   : CommandExecutionContext.ForReplica(item.Connection);

                var commandType = item.Command[0].ToUpperInvariant();
                var args = item.Command.Skip(1).ToList();

                var response = await _dispatcher.DispatchAsync(
                    commandType,
                    args,
                    context,
                    stoppingToken);

                var sendResponse = item.IsFromClient && !string.IsNullOrEmpty(response);

                _logger.LogDebug(
                    "Processed {Command} (fromClient: {IsFromClient}, responseLength: {ResponseLength}, sent: {Sent})",
                    commandType, item.IsFromClient, response?.Length ?? 0, sendResponse);

                if (sendResponse)
                {
                    await item.Connection.SendRawDataAsync(Encoding.UTF8.GetBytes(response!));
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                _logger.LogDebug("Command processing cancelled");
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error processing command {Command}", item.Command[0]);
            }

            return true;
        }

        private static bool IsBlockingRead(CommandQueueItem item)
        {
            return item.Command[0].Equals("XREAD", StringComparison.OrdinalIgnoreCase) && 
                    item.Command.Contains("BLOCK", StringComparer.OrdinalIgnoreCase);
        }
    }
}