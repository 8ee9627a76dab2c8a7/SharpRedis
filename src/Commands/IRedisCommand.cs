using codecrafters_redis.src.Application;

namespace codecrafters_redis.src.Commands
{
    public interface IRedisCommand
    {
        Task<string> ExecuteAsync(List<string> args, CommandExecutionContext context);
    }
}
