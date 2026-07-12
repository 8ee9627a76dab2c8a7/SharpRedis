using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public record SetCommand : ICommand
{
    public const string Name = "SET";
    public string CommandType => Name;
    public required string Key { get; init; }
    public required string Value { get; init; }
    public TimeSpan? ExpiryMs { get; init; }
}
