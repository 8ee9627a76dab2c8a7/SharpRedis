using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Commands.Handlers;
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
    }

    private static readonly HashSet<string> NewSystemCommands = new()
    {
        "PING", "SET", "ECHO", "GET", "INFO","REPLICAOF","REPLCONF", "PSYNC"
    };

    public async Task<string> ProcessCommandAsync(List<string> args, CommandContext context, CancellationToken cancellationToken)
    {
        if (args.Count == 0)
            return RespFormatter.Error("ERR empty command");


        var commandName = args[0].ToUpper();

        Console.WriteLine($"[DEBUG] ProcessCommandAsync called with command: {commandName}");
        Console.WriteLine($"[DEBUG] ServiceProvider is null: {_serviceProvider == null}");
        Console.WriteLine($"[DEBUG] Checking PING condition: {commandName == "PING"} && {_serviceProvider != null}");

        if (NewSystemCommands.Contains(commandName) && _serviceProvider != null)
        {
            return await ProcessNewCommandAsync(commandName, args.Skip(1).ToList(), context, cancellationToken);
        }

        Console.WriteLine($"[DEBUG] Trying old system for: {commandName}");

        if (_commands.TryGetValue(commandName, out var command))
        {
            Console.WriteLine($"[DEBUG] Using old system for: {commandName}");
            return await command.ExecuteAsync(args.Skip(1).ToList(), context);
        }

        return RespFormatter.Error("ERR unknown command");
    }

    private async Task<string> ProcessNewCommandAsync(string commandName, List<string> args, CommandContext context, CancellationToken cancellationToken)
    {
        try
        {
            if (commandName == "PING")
            {
                var pingCommand = new PingCommand
                {
                    Message = args.Count > 0 ? args[0] : null
                };
                var pingHandler = _serviceProvider!.GetKeyedService<ICommandHandler<PingCommand>>("PING");
                if (pingHandler == null)
                    return RespFormatter.Error("ERR PING handler not found");

                Console.WriteLine($"[DEBUG] Using new Command Pattern for PING");
                return await pingHandler.HandleAsync(pingCommand);
            }
            else if (commandName == "SET")
            {
                var setCommand = new SetCommand
                {
                    Key = args.Count > 0 ? args[0] : "",
                    Value = args.Count > 1 ? args[1] : "",
                    ExpiryMs = ParseExpiry(args),
                    Context = context
                };

                var setHandler = _serviceProvider!.GetKeyedService<ICommandHandler<SetCommand>>("SET");
                if (setHandler == null)
                    return RespFormatter.Error("ERR SET handler not found");

                Console.WriteLine($"[DEBUG] Using new Command Pattern for SET");
                return await setHandler.HandleAsync(setCommand);
            }
            else if (commandName == "ECHO")
            {
                var echoCommand = new EchoCommand
                {
                    Message = args.Count > 0 ? args[0] : ""
                };

                var echoHandler = _serviceProvider!.GetKeyedService<ICommandHandler<EchoCommand>>("ECHO");
                if (echoHandler == null)
                    return RespFormatter.Error("ERR ECHO handler not found");

                Console.WriteLine($"[DEBUG] Using new Command Pattern for ECHO");
                return await echoHandler.HandleAsync(echoCommand);
            }
            else if (commandName == "GET")
            {
                var getCommand = new GetCommand
                {
                    Key = args.Count > 0 ? args[0] : ""
                };

                var getHandler = _serviceProvider!.GetKeyedService<ICommandHandler<GetCommand>>("GET");
                if (getHandler == null)
                    return RespFormatter.Error("ERR GET handler not found");

                Console.WriteLine($"[DEBUG] Using new Command Pattern for GET");
                return await getHandler.HandleAsync(getCommand);
            }
            else if (commandName == "INFO")
            {
                var infoCommand = new InfoCommand
                {
                    Section = args.Count > 0 ? args[0] : ""
                };

                var infoHandler = _serviceProvider!.GetKeyedService<ICommandHandler<InfoCommand>>("INFO");
                if (infoHandler == null)
                    return RespFormatter.Error("ERR INFO handler not found");

                Console.WriteLine($"[DEBUG] Using new Command Pattern for INFO");
                return await infoHandler.HandleAsync(infoCommand);
            }
            else if (commandName == "REPLICAOF")
            {
                var replicaOfCommand = new ReplicaOfCommand
                {
                    MasterHost = args.Count > 0 ? args[0] : "",
                    MasterPort = args.Count > 1 ? args[1] : ""
                };
                var replicaOfHandler = _serviceProvider!.GetKeyedService<ICommandHandler<ReplicaOfCommand>>("REPLICAOF");
                if (replicaOfHandler == null)
                    return RespFormatter.Error("ERR REPLICAOF handler not found");
                Console.WriteLine($"[DEBUG] Using new Command Pattern for REPLICAOF");
                return await replicaOfHandler.HandleAsync(replicaOfCommand);
            }
            else if (commandName == "REPLCONF")
            {
                var replConfCommand = new ReplConfCommand
                {
                    SubCommand = args.Count > 0 ? args[0] : "",
                    Value = args.Count > 1 ? args[1] : ""
                };
                var replConfHandler = _serviceProvider!.GetKeyedService<ICommandHandler<ReplConfCommand>>("REPLCONF");
                if (replConfHandler == null)
                    return RespFormatter.Error("ERR REPLICAOF handler not found");
                Console.WriteLine($"[DEBUG] Using new Command Pattern for REPLICAOF");
                return await replConfHandler.HandleAsync(replConfCommand);
            }
            else if (commandName == "PSYNC")
            {
                var psyncCommand = new PsyncCommand
                {
                    ReplicationId = args.Count > 0 ? args[0] : "",
                    Offset = args.Count > 1 && long.TryParse(args[1], out long offset) ? offset : -1
                };
                var psyncHandler = _serviceProvider!.GetKeyedService<ICommandHandler<PsyncCommand>>("PSYNC");
                if (psyncHandler == null)
                    return RespFormatter.Error("ERR REPLICAOF handler not found");
                Console.WriteLine($"[DEBUG] Using new Command Pattern for REPLICAOF");
                var result = await psyncHandler.HandleAsync(psyncCommand);

                return result;
            }
            else
            {
                return RespFormatter.Error("ERR command not implemented in new system");
            }

        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] New command system error: {ex.Message}");
            return RespFormatter.Error($"ERR {ex.Message}");
        }
    }

    private static int? ParseExpiry(List<string> args)
    {
        for (int i = 0; i < args.Count - 1; i++)
        {
            if (args[i].Equals("PX", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(args[i + 1], out int milliseconds))
            {
                return milliseconds;
            }
        }
        return null;
    }
}
