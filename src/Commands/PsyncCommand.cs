using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public record PsyncCommand : ICommand
{
    public const string Name = "PSYNC";
    public string CommandType => Name;
    public required string ReplicationId { get; init; }
    public long Offset { get; init; } = -1;

}