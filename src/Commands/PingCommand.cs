using codecrafters_redis.src.Protocol;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Commands
{
    public class PingCommand : IRedisCommand
    {
        public Task<string> ExecuteAsync(List<string> args, CommandContext context)
        {
            return Task.FromResult(RespFormatter.SimpleString("PONG"));
        }
    }
}
