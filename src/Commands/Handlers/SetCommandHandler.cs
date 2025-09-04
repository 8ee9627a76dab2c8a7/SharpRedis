using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.EventBus.Events;
using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Services;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Commands.Handlers;

public class SetCommandHandler : ICommandHandler<SetCommand>
{
    private readonly SimpleEventBus _eventBus;
    private readonly ILogger<SetCommandHandler> _logger;
    public SetCommandHandler(SimpleEventBus eventBus, ILogger<SetCommandHandler> logger)
    {
        _eventBus = eventBus;
        _logger = logger;
    }

    //public Task<string> ExecuteAsync(List<string> args, CommandContext context)
    //{
    //    if (args.Count < 2)
    //        return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'set' command"));

    //    var key = args[0];
    //    var value = args[1];

    //    if (args.Count == 4 && args[2].ToLower() == "px" && int.TryParse(args[3], out int ttl))
    //    {
    //        CacheService.Instance.Set(key, value, ttl);
    //    }
    //    else
    //    {
    //        CacheService.Instance.Set(key, value);
    //    }

    //    _logger.LogDebug($"[DEBUG] SetCommand - IsFromClient: {context.IsFromClient}");

    //    if (context.IsFromClient)
    //    {
    //        _logger.LogDebug($"[DEBUG] Publishing SET event for replication");

    //        _eventBus.Publish(new CommandExecutedEvent
    //        {
    //            CommandName = "SET",
    //            Args = args,
    //            IsFromClient = context.IsFromClient
    //        });

    //        _logger.LogDebug("[DEBUG] Event published");
    //        _logger.LogDebug($"Event SET {key} {value}");

    //        return Task.FromResult(RespFormatter.SimpleString("OK"));
    //    }
    //    else
    //    {
    //        _logger.LogDebug($"[DEBUG] SET from master, no response needed");
    //        return Task.FromResult(RespFormatter.SimpleString(null));
    //    }
    //}

    public Task<string> HandleAsync(SetCommand command)
    {
        try
        {
            _logger.LogDebug("Processing SET command - Key: {Key}, Value: {Value}, IsFromClient: {IsFromClient}",
                   command.Key, command.Value, command.Context.IsFromClient);

            if (string.IsNullOrEmpty(command.Key) || string.IsNullOrEmpty(command.Value))
                return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'set' command"));

            if (command.ExpiryMs.HasValue)
            {
                CacheService.Instance.Set(command.Key, command.Value, command.ExpiryMs);
            }
            else
            {
                CacheService.Instance.Set(command.Key, command.Value);
            }

            if (command.Context.IsFromClient)
            {
                _logger.LogDebug($"[DEBUG] Publishing SET event for replication");

                _eventBus.Publish(new CommandExecutedEvent
                {
                    CommandName = "SET",
                    Args = CreateArgsList(command),
                    IsFromClient = command.Context.IsFromClient
                });

                _logger.LogDebug("[DEBUG] Event published");
                _logger.LogDebug($"Event SET {command.Key} {command.Value}");

                return Task.FromResult(RespFormatter.SimpleString("OK"));
            }
            else
            {
                _logger.LogDebug($"[DEBUG] SET from master, no response needed");
                return Task.FromResult(RespFormatter.SimpleString(null));
            }
        }
        catch (Exception)
        {

            throw;
        }
    }

    private static List<string> CreateArgsList(SetCommand command)
    {
        var args = new List<string> { command.Key, command.Value };

        if (command.ExpiryMs.HasValue)
        {
            args.Add("PX");
            args.Add(command.ExpiryMs.Value.ToString());
        }

        return args;
    }
}
