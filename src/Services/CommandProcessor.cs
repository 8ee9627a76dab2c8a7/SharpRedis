using codecrafters_redis.src.Commands;
using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.Protocol;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Services
{
    public class CommandProcessor
    {
        private readonly bool _isReplica;
        private readonly CacheService _cacheService;
        private readonly Dictionary<string, IRedisCommand> _commands;

        public CommandProcessor(bool isReplica, SimpleEventBus? eventBus = null)
        {
            _isReplica = isReplica;

            // Register all commands
            _commands = new Dictionary<string, IRedisCommand>
            {
                { "PING", new PingCommand() },
                { "ECHO", new EchoCommand() },
                { "GET", new GetCommand() },
                { "SET", new SetCommand(eventBus) },
                { "INFO", new InfoCommand(_isReplica) },
                { "REPLICAOF", new ReplicaOfCommand() },
                { "REPLCONF", new ReplConfCommand() },
                { "PSYNC", new PsyncCommand() }
            };
        }

        public async Task<string> ProcessCommandAsync(List<string> args, CommandContext context)
        {
            if (args.Count == 0)
                return RespFormatter.Error("ERR empty command");

            var commandName = args[0].ToUpper();

            if (_commands.TryGetValue(commandName, out var command))
            {
                return await command.ExecuteAsync(args.Skip(1).ToList(), context);
            }

            return RespFormatter.Error("ERR unknown command");
        }
    }
}
