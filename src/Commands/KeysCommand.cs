using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public record KeysCommand : ICommand
{
    public const string Name = "KEYS";
    public string CommandType => Name;
    public string Pattern { get; init; } = "*";
}
