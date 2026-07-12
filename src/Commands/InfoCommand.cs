using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public record InfoCommand : ICommand
{
    public const string Name = "INFO";
    public string CommandType => Name;
    public string? Section { get; init; } = "replication";
}
