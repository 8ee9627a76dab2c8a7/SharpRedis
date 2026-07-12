using codecrafters_redis.src.Application;
using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.EventBus.Events;
using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Services;
using codecrafters_redis.src.Storage;
using Microsoft.Extensions.Logging;

namespace codecrafters_redis.src.Commands.Handlers;

public class SetCommandHandler(SimpleEventBus eventBus,
                        IInMemoryStorage database,
                        ILogger<SetCommandHandler> logger) : CommandHandlerBase<SetCommand>
{
    public override async Task<string> HandleAsync(SetCommand command, CommandExecutionContext context)
    {
        logger.LogDebug("Processing SET command - Key: {Key}, Value: {Value}, IsFromClient: {IsFromClient}",
                   command.Key, command.Value, context.IsFromClient);

        if (string.IsNullOrEmpty(command.Key) || string.IsNullOrEmpty(command.Value))
            return RespFormatter.Error("ERR wrong number of arguments for 'set' command");

        if (command.ExpiryMs.HasValue)
        {            
            database.Set(command.Key, command.Value, command.ExpiryMs);
        }
        else
        {
            database.Set(command.Key, command.Value, null);
        }

        if (context.IsFromClient)
        {
            logger.LogDebug("Publishing SET event for replication");

            await eventBus.PublishAsync(new CommandExecutedEvent
            {
                CommandName = "SET",
                Args = CreateArgsList(command),
                IsFromClient = context.IsFromClient
            });

            logger.LogDebug("Event published - SET {Key} {Value}", command.Key, command.Value);

            return RespFormatter.SimpleString("OK");
        }
        else
        {
            logger.LogDebug("SET from master, no response needed");
            return RespFormatter.SimpleString(string.Empty);
        }
    }

    private static List<string> CreateArgsList(SetCommand command)
    {
        var args = new List<string> { command.Key, command.Value };

        if (command.ExpiryMs.HasValue)
        {
            args.Add("PX");
            args.Add(command.ExpiryMs.Value.ToString());
        }

        return args;
    }

    public Task<string> HandleAsync(ICommand command, CommandExecutionContext context)
    => HandleAsync((SetCommand)command, context);
}
