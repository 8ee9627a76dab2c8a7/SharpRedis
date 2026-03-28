using codecrafters_redis.src.Application;
using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Storage;
using Microsoft.Extensions.Logging;

namespace codecrafters_redis.src.Commands.Handlers;

public class TypeCommandHandler(
        IInMemoryStorage database,  
        ILogger<TypeCommandHandler> logger) : ICommandHandler<TypeCommand>
{
    public Task<string> HandleAsync(
        TypeCommand command, 
        CommandExecutionContext context)
    {
        var exists = database.TryGetRecord<Record>(command.Key, out var record);

        if (!exists || record is null)
        {
            return Task.FromResult(RespFormatter.SimpleString("none"));
        }

        var type = record.Type;

        logger.LogDebug("TYPE {Key} → {Type}", command.Key, type);

        return Task.FromResult(RespFormatter.SimpleString(type));
    }

    public Task<string> HandleAsync(ICommand command, CommandExecutionContext context)
    => HandleAsync((TypeCommand)command, context);
}
