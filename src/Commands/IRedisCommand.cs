namespace codecrafters_redis.src.Commands
{
    public interface IRedisCommand
    {
        Task<string> ExecuteAsync(List<string> args, CommandContext context);
    }
}
