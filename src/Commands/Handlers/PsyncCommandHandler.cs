using codecrafters_redis.src.Protocol;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Commands.Handlers
{
    public class PsyncCommandHandler : ICommandHandler<PsyncCommand>
    {
        public Task<string> HandleAsync(PsyncCommand command)
        {
            if (string.IsNullOrEmpty(command.ReplicationId))
            {
                return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'PSYNC' command"));
            }

            if (!command.Context.IsFromClient)
            {
                return Task.FromResult(RespFormatter.Error("ERR PSYNC not allowed from replica"));
            }

            string response = RespFormatter.SimpleString("FULLRESYNC 8371b4fb1155b71f4a04d3e1bc3e18c4a990aeeb 0");

            return Task.FromResult(response);
        }

    }
}
