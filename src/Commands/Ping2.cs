using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Protocol;

public class Ping2Command : IRedisCommand
{
    public Task<string> ExecuteAsync(List<string> args, CommandContext context)
    {
        return Task.FromResult(RespFormatter.SimpleString("PONG"));
    }
}