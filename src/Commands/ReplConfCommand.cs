
using codecrafters_redis.src.Protocol;

namespace codecrafters_redis.src.Commands
{
    public class ReplConfCommand : IRedisCommand
    {
        public Task<string> ExecuteAsync(List<string> args, CommandContext context)
        {
            if (args.Count < 2)
            {
                return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'REPLCONF' command"));
            }

            string response = RespFormatter.SimpleString("OK");

            return Task.FromResult(response);
        }
    }
}