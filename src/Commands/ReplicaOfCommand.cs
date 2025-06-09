using codecrafters_redis.src.Protocol;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Commands
{
    public class ReplicaOfCommand : IRedisCommand
    {
        public Task<string> ExecuteAsync(List<string> args, CommandContext context)
        {
            if (args.Count < 2)
                return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'replicaof' command"));

            var masterHost = args[0];
            var masterPort = args[1];

            // Configure this server as a replica
            string response = $"Replicaof {masterHost}:{masterPort}\r\n";

            // send PING command
            response += $"*1\r\n$4\r\nPING\r\n";

            // We return a confirmation to the client
            return Task.FromResult(response);
        }
    }
}
