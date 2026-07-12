using codecrafters_redis.src.Application;
using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.Models;
using codecrafters_redis.src.Protocol;
using Microsoft.Extensions.Logging;

namespace codecrafters_redis.src.Commands.Handlers;

public class InfoCommandHandler : CommandHandlerBase<InfoCommand>
{
    private readonly IRedisConfiguration _redisConfiguration;
    private readonly ILogger<InfoCommandHandler> _logger;
    public InfoCommandHandler(IRedisConfiguration redisConfiguration, ILogger<InfoCommandHandler> logger)
    {
        _redisConfiguration = redisConfiguration;
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }
    public override Task<string> HandleAsync(InfoCommand command, CommandExecutionContext context)
    {

        var section = command.Section?.ToLower() ?? "default";

        return Task.FromResult(section switch
        {
            "replication" => GenerateReplicationInfo(),
            _ => GenerateDefaultInfo()
        });
    }

    private string GenerateReplicationInfo()
    {
        var info = new List<string>();

        if (_redisConfiguration.IsReplica)
        {
            info.Add("role:slave");
            info.Add("connected_slaves:0");
            info.Add("master_replid:8371b4fb1155b71f4a04d3e1bc3e18c4a990aeeb");
            info.Add("master_repl_offset:0");
            info.Add("second_repl_offset:-1");
            info.Add("repl_backlog_active:0");
            info.Add("repl_backlog_size:1048576");
            info.Add("repl_backlog_first_byte_offset:0");
            info.Add("repl_backlog_histlen:");
        }
        else
        {
            info.Add("role:master");
            info.Add("connected_slaves:0");
            info.Add("master_repl_offset:0");
            info.Add("master_replid:8371b4fb1155b71f4a04d3e1bc3e18c4a990aeeb");
        }
        var infoString = string.Join("\r\n", info);
        return RespFormatter.BulkString(infoString);
    }

    private string GenerateDefaultInfo()
    {
        var current = new Dictionary<string, string>
        {
            { "role", _redisConfiguration.IsReplica ? "slave" : "master" },
            { "connected_clients", "0" },
        };

        return RespFormatter.BulkString(current);
    }


}
