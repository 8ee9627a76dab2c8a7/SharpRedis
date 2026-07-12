using codecrafters_redis.src.Application;
using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Storage;
using Microsoft.Extensions.Logging;

namespace codecrafters_redis.src.Commands.Handlers;

public class KeysCommandHandler(IInMemoryStorage memoryStorage, ILogger<KeysCommandHandler> logger) : CommandHandlerBase<KeysCommand>
{
    public override Task<string> HandleAsync(KeysCommand command, CommandExecutionContext context)
    {
        var allKeys = memoryStorage.GetAllKeys();
        var pattern = command.Pattern ?? "*";
        var matchingKeys = allKeys;
        var respResult = RespFormatter.Array(matchingKeys
                        .Select(key => RespFormatter.BulkString(key))
                        .ToArray());
        return Task.FromResult(respResult);
    }

    }
