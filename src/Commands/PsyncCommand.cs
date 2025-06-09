
using codecrafters_redis.src.Protocol;

namespace codecrafters_redis.src.Commands
{
    public class PsyncCommand : IRedisCommand
    {
        public Task<string> ExecuteAsync(List<string> args, CommandContext context)
        {
            if (args.Count < 2)
            {
                return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'PSYNC' command"));
            }

            if (!context.IsFromClient)
            {
                return Task.FromResult(RespFormatter.Error("ERR PSYNC not allowed from replica"));
            }

            string response = RespFormatter.SimpleString("FULLRESYNC 8371b4fb1155b71f4a04d3e1bc3e18c4a990aeeb 0");

            return Task.FromResult(response);   
        }
    }
}