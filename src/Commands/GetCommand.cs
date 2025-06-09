using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.EventBus.Events;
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

        public Task<string> ExecuteAsync(List<string> args, CommandContext context)
        {
            if (args.Count < 1)
                return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'get' command"));

            string key = args[0];
            Console.WriteLine($"[DEBUG] === GET COMMAND DEBUG ===");
            Console.WriteLine($"[DEBUG] Looking for key: '{key}'");
            Console.WriteLine($"[DEBUG] Cache instance ID: {CacheService.Instance.GetHashCode()}");
            Console.WriteLine($"[DEBUG] Total keys in cache: {CacheService.Instance.Count}");
            Console.WriteLine($"[DEBUG] All keys: [{string.Join(", ", CacheService.Instance.GetAllKeys())}]");

            var value = CacheService.Instance.Get(key);
            Console.WriteLine($"[DEBUG] GET '{key}' from singleton cache: {value ?? "null"}");

            if (value != null)
            {
                return Task.FromResult(RespFormatter.BulkString(value));
            }

            return Task.FromResult(RespFormatter.BulkString(value));
        }
    }
}
