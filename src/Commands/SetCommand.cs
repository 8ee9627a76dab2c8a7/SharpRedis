using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.EventBus.Events;
using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Services;

namespace codecrafters_redis.src.Commands;

public class SetCommand : ICommand
{
    public static string Name => "SET";
    public string CommandType => "SET";
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public int? ExpiryMs { get; set; }
    public CommandContext Context { get; set; } = new();
}
