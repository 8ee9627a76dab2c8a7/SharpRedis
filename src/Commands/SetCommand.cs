using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Commands
{
    public class SetCommand : IRedisCommand
    {
        private readonly CacheService _cacheService;

        public SetCommand(CacheService cacheService)
        {
            _cacheService = cacheService;
        }

        public Task<string> ExecuteAsync(List<string> args)
        {
            if (args.Count < 2)
                return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'set' command"));

            var key = args[0];
            var value = args[1];

            if (args.Count == 4 && args[2].ToLower() == "px" && int.TryParse(args[3], out int ttl))
            {
                _cacheService.Set(key, value, ttl);
            }
            else
            {
                _cacheService.Set(key, value);
            }

            return Task.FromResult(RespFormatter.SimpleString("OK"));
        }
    }
}
