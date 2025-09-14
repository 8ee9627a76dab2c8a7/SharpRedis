using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Commands
{
    public class RedisCommandFactory : ICommandFactory
    {
        public object CreateCommand(string commandName, List<string> args, CommandContext context)
        {
            return commandName switch
            {
                "PING" => new PingCommand { Message = args.ElementAtOrDefault(0) },
                "SET" => new SetCommand
                {
                    Key = args.ElementAtOrDefault(0) ?? "",
                    Value = args.ElementAtOrDefault(1) ?? "",
                    ExpiryMs = ParseExpiry(args),
                    Context = context
                },
                "GET" => new GetCommand { Key = args.ElementAtOrDefault(0) ?? "" },
                "ECHO" => new EchoCommand { Message = args.ElementAtOrDefault(0) ?? "" },
                "INFO" => new InfoCommand { Section = args.ElementAtOrDefault(0) ?? "" },
                "REPLICAOF" => new ReplicaOfCommand
                {
                    MasterHost = args.ElementAtOrDefault(0) ?? "",
                    MasterPort = args.ElementAtOrDefault(1) ?? ""
                },
                "REPLCONF" => new ReplConfCommand
                {
                    SubCommand = args.ElementAtOrDefault(0) ?? "",
                    Value = args.ElementAtOrDefault(1) ?? ""
                },
                "PSYNC" => new PsyncCommand
                {
                    ReplicationId = args.ElementAtOrDefault(0) ?? "",
                    Offset = ParseOffset(args.ElementAtOrDefault(1)),
                    Context = context
                },
                _ => throw new ArgumentException($"Unknown command: {commandName}")
            };
        }

        private static int? ParseExpiry(List<string> args)
        {
            for (int i = 0; i < args.Count - 1; i++)
            {
                if (args[i].Equals("PX", StringComparison.OrdinalIgnoreCase) &&
                    int.TryParse(args[i + 1], out int milliseconds))
                    return milliseconds;
            }
            return null;
        }

        private static long ParseOffset(string? offsetStr)
        {
            return offsetStr != null && long.TryParse(offsetStr, out long offset) ? offset : -1;
        }
    }
}
