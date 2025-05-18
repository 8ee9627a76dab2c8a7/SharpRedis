using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Commands
{
    public class GetCommand : IRedisCommand
    {
        private readonly CacheService _cacheService;

        public GetCommand(CacheService cacheService)
        {
            _cacheService = cacheService;
        }

        public Task<string> ExecuteAsync(List<string> args)
        {
            if (args.Count < 1)
                return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'get' command"));

            var key = args[0];
            var value = _cacheService.Get(key);

            return Task.FromResult(RespFormatter.BulkString(value));
        }
    }
}
