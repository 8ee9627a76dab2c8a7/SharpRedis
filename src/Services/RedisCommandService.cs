using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Commands.Handlers;
using codecrafters_redis.src.Protocol;
using Microsoft.Extensions.DependencyInjection;

namespace codecrafters_redis.src.Services;

public class RedisCommandService : IRedisCommandService
{
    private readonly bool _isReplica;
    private readonly IServiceProvider? _serviceProvider;
    private readonly ICommandFactory _commandFactory;

    public RedisCommandService(bool isReplica,
                              IServiceProvider? serviceProvider = null,
                              ICommandFactory? commandFactory = null)
    {
        _isReplica = isReplica;
        _serviceProvider = serviceProvider;
        _commandFactory = commandFactory ?? new RedisCommandFactory();
    }

    public async Task<string> ProcessCommandAsync(List<string> args, CommandContext context, CancellationToken cancellationToken)
    {
        if (args.Count == 0)
            return RespFormatter.Error("ERR empty command");

        var commandName = args[0].ToUpper();

        if (_serviceProvider != null)
        {
            return await ProcessWithFactoryAsync(commandName, args.Skip(1).ToList(), context, cancellationToken);
        }

        return RespFormatter.Error("ERR ServiceProvider not available");
    }

    private async Task<string> ProcessWithFactoryAsync(string commandName, List<string> args, CommandContext context, CancellationToken cancellationToken)
    {
        try
        {
            Console.WriteLine($"[DEBUG] Processing command {commandName} with Factory Pattern");
            var command = _commandFactory.CreateCommand(commandName, args, context);
            var commandType = command.GetType();
            var handlerType = typeof(ICommandHandler<>).MakeGenericType(commandType);

            var handler = _serviceProvider!.GetService(handlerType);

            Console.WriteLine($"[DEBUG] Handler type: {handlerType.Name}");
            Console.WriteLine($"[DEBUG] Handler found: {handler != null}");

            if (handler == null)
            {
                Console.WriteLine($"[ERROR] No handler found for command: {commandName}");
                return RespFormatter.Error($"ERR {commandName} handler not found");
            }

            var handleMethod = handlerType.GetMethod("HandleAsync");
            if (handleMethod == null)
            {
                Console.WriteLine($"[ERROR] HandleAsync method not found for handler: {handlerType.Name}");
                return RespFormatter.Error($"ERR Invalid handler for {commandName}");
            }
            var task = (Task<string>)handleMethod.Invoke(handler, new object[] { command })!;
            var result = await task;
            Console.WriteLine($"[DEBUG] Command {commandName} processed successfully with Factory Pattern");
            return result;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] Factory command system error for {commandName}: {ex.Message}");
            return RespFormatter.Error($"ERR {ex.Message}");
        }
    }
}