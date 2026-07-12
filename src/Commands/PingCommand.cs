using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public record PingCommand : ICommand
{
    public const string Name = "PING";
    public string CommandType => Name;
    public string? Message { get; init; }
}
