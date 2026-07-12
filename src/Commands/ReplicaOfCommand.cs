using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public class ReplicaOfCommand : ICommand
{
    public const string Name = "REPLICAOF";
    public string CommandType => Name;

    public string MasterHost { get; set; } = string.Empty;
    public string MasterPort { get; set; } = string.Empty;
}
