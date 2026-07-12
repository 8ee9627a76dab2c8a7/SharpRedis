using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public class XReadCommand : ICommand
{
    public const string Name = "XREAD";
    public string CommandType => Name;
    public required string StreamKey { get; init; }
    public string StartId { get; init; } = "-";
}
