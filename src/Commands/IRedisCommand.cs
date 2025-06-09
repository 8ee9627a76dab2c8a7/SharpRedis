using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Commands
{
    public interface IRedisCommand
    {
        Task<string> ExecuteAsync(List<string> args, CommandContext context);
    }
}
