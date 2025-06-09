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
    public class SetCommand : IRedisCommand
    {
        private readonly SimpleEventBus _eventBus;

        public SetCommand(SimpleEventBus eventBus)
        {
            _eventBus = eventBus;
        }

        public Task<string> ExecuteAsync(List<string> args, CommandContext context)
        {
            if (args.Count < 2)
                return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'set' command"));

            var key = args[0];
            var value = args[1];

            if (args.Count == 4 && args[2].ToLower() == "px" && int.TryParse(args[3], out int ttl))
            {
                CacheService.Instance.Set(key, value, ttl);
            }
            else
            {
                CacheService.Instance.Set(key, value);
            }

            Console.WriteLine($"[DEBUG] SetCommand - IsFromClient: {context.IsFromClient}");

            if (context.IsFromClient)
            {
                Console.WriteLine($"[DEBUG] Publishing SET event for replication");

                _eventBus.Publish(new CommandExecutedEvent
                {
                    CommandName = "SET",
                    Args = args,
                    IsFromClient = context.IsFromClient
                });

                Console.WriteLine("[DEBUG] Event published");
                Console.WriteLine($"Event SET {key} {value}");

                return Task.FromResult(RespFormatter.SimpleString("OK"));
            }
            else
            {
                Console.WriteLine($"[DEBUG] SET from master, no response needed");
                return Task.FromResult(RespFormatter.SimpleString(null));
            }            
        }
    }
}
