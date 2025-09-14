using codecrafters_redis.src.Commands;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Services
{
    public interface IRedisCommandService
    {
        Task<string> ProcessCommandAsync(List<string> args, CommandContext context, CancellationToken cancellationToken = default);
    }
}
