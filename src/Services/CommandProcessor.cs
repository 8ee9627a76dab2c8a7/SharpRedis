using codecrafters_redis.src.Commands;
using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.Protocol;
using Microsoft.Extensions.DependencyInjection;

namespace codecrafters_redis.src.Services;

public class CommandProcessor
{
    private readonly bool _isReplica;
    private readonly CacheService _cacheService;
    private readonly Dictionary<string, IRedisCommand> _commands;
    private readonly IServiceProvider? _serviceProvider;

    public CommandProcessor(bool isReplica, 
                        SimpleEventBus? eventBus = null, 
                        IServiceProvider? serviceProvider = null)
    {
        _isReplica = isReplica;
        _serviceProvider = serviceProvider;
        _commands = new Dictionary<string, IRedisCommand>
        {
            { "ECHO", new EchoCommand() },
            { "GET", new GetCommand() },
            { "SET", new SetCommand(eventBus) },
            { "INFO", new InfoCommand(_isReplica) },
            { "REPLICAOF", new ReplicaOfCommand() },
            { "REPLCONF", new ReplConfCommand() },
            { "PSYNC", new PsyncCommand() }
        };
    }

    public async Task<string> ProcessCommandAsync(List<string> args, CommandContext context, CancellationToken cancellationToken)
    {
        if (args.Count == 0)
            return RespFormatter.Error("ERR empty command");


        var commandName = args[0].ToUpper();

        Console.WriteLine($"[DEBUG] ProcessCommandAsync called with command: {commandName}");
        Console.WriteLine($"[DEBUG] ServiceProvider is null: {_serviceProvider == null}");
        Console.WriteLine($"[DEBUG] Checking PING condition: {commandName == "PING"} && {_serviceProvider != null}");

        if (commandName == "PING" && _serviceProvider != null)
        {
            return  await ProcessNewCommandAsync(commandName, args.Skip(1).ToList(), context, cancellationToken);
        }

        if (_commands.TryGetValue(commandName, out var command))
        {
            return await command.ExecuteAsync(args.Skip(1).ToList(), context);
        }

        return RespFormatter.Error("ERR unknown command");
    }

    private async Task<string> ProcessNewCommandAsync(string commandName, List<string> args, CommandContext context, CancellationToken cancellationToken)
    {
        try
        {
            var pingCommand = new PingCommand
            {
                Message = args.Count > 0 ? args[0] : null
            };

            var handler = _serviceProvider!.GetKeyedService<ICommandHandler<PingCommand>>("PING");
            if (handler == null)
            {
                Console.WriteLine("[ERROR] PING handler not found in KeyedServices");
                return RespFormatter.Error("ERR handler not found");
            }

            Console.WriteLine($"[DEBUG] Using new Command Pattern for PING");
            return await handler.HandleAsync(pingCommand);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] New command system error: {ex.Message}");
            return RespFormatter.Error($"ERR {ex.Message}");
        }
    }
}
