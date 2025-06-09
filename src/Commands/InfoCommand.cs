using codecrafters_redis.src.Protocol;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Commands
{
    public class InfoCommand : IRedisCommand
    {
        private readonly bool _isReplica;

        public InfoCommand(bool isReplica)
        {
            _isReplica = isReplica;
        }

        public Task<string> ExecuteAsync(List<string> args, CommandContext context)
        {
            if (args.Count < 1)
                return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'info' command"));

            var section = args[0].ToLower();

            return Task.FromResult(section switch
            {
                "replication" => GenerateReplicationInfo(),
                _ => GenerateDefaultInfo()
            });
        }

        private string GenerateReplicationInfo()
        {
            var info = new Dictionary<string, string>();

            if (_isReplica)
            {
                info.Add("role", "slave");
                info.Add("connected_slaves", "0");
                info.Add("master_replid", "8371b4fb1155b71f4a04d3e1bc3e18c4a990aeeb");
                info.Add("master_repl_offset", "0");
                info.Add("second_repl_offset", "-1");
                info.Add("repl_backlog_active", "0");
                info.Add("repl_backlog_size", "1048576");
                info.Add("repl_backlog_first_byte_offset", "0");
                info.Add("repl_backlog_histlen", "");
            }
            else
            {
                info.Add("role", "master");
                info.Add("connected_slaves", "0");
                info.Add("master_repl_offset", "0");
                info.Add("master_replid", "8371b4fb1155b71f4a04d3e1bc3e18c4a990aeeb");
            }

            return RespFormatter.BulkString(info);
        }

        private string GenerateDefaultInfo()
        {
            var current = new Dictionary<string, string>
            {
                { "role", _isReplica ? "slave" : "master" },
                { "connected_clients", "0" },
            };

            return RespFormatter.BulkString(current);
        }
    }
}
