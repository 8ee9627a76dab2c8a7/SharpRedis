using codecrafters_redis.src.Protocol;

namespace codecrafters_redis.src.Commands.Handlers;

public class EchoCommandHandler : ICommandHandler<EchoCommand>
{
    public Task<string> HandleAsync(EchoCommand command)
    {
        if (string.IsNullOrEmpty(command.Message))
            return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'echo' command"));
        return Task.FromResult(RespFormatter.BulkString(command.Message));
    }
}
