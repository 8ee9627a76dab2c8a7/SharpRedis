using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Services;
using Microsoft.Extensions.Logging;

namespace codecrafters_redis.src.Commands.Handlers;

public class GetCommandHandler : ICommandHandler<GetCommand>
{
    private readonly ILogger<GetCommandHandler> _logger;

    public GetCommandHandler(ILogger<GetCommandHandler> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public Task<string> HandleAsync(GetCommand command)
    {
        if (string.IsNullOrEmpty(command.Key))
            return Task.FromResult(RespFormatter.Error("ERR wrong number of arguments for 'get' command"));

        string key = command.Key;
        _logger.LogDebug($"[DEBUG] === GET COMMAND DEBUG ===");
        _logger.LogDebug($"[DEBUG] Looking for key: '{key}'");
        _logger.LogDebug($"[DEBUG] Cache instance ID: {CacheService.Instance.GetHashCode()}");
        _logger.LogDebug($"[DEBUG] Total keys in cache: {CacheService.Instance.Count}");
        _logger.LogDebug($"[DEBUG] All keys: [{string.Join(", ", CacheService.Instance.GetAllKeys())}]");

        var value = CacheService.Instance.Get(key);
        _logger.LogDebug($"[DEBUG] GET '{key}' from singleton cache: {value ?? "null"}");

        if (value != null)
        {
            return Task.FromResult(RespFormatter.BulkString(value));
        }

        return Task.FromResult(RespFormatter.BulkString(value));
    }
}
