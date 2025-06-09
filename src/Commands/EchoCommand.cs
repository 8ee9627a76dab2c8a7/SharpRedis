using codecrafters_redis.src.Protocol;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Commands
{
    public class EchoCommand : IRedisCommand
    {
        public Task<string> ExecuteAsync(List<string> args, CommandContext context)
        {
            if (args.Count < 1)
                return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'echo' command"));

            return Task.FromResult(RespFormatter.BulkString(args[0]));
        }
    }
}
