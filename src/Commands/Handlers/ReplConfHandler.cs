using codecrafters_redis.src.Protocol;

namespace codecrafters_redis.src.Commands.Handlers;

public class ReplConfHandler : ICommandHandler<ReplConfCommand>
{
    public Task<string> HandleAsync(ReplConfCommand command)
    {
        if (string.IsNullOrEmpty(command.SubCommand) || string.IsNullOrEmpty(command.Value))
        {
            return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'REPLCONF' command"));
        }

        string response = RespFormatter.SimpleString("OK");

        return Task.FromResult(response);
    }
}
