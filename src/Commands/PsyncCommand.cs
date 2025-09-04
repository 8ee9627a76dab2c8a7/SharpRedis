using codecrafters_redis.src.Protocol;

namespace codecrafters_redis.src.Commands;

public class PsyncCommand : ICommand
{
    public static string Name => "PSYNC";
    public string CommandType => "PSYNC";
    public string ReplicationId { get; set; } = string.Empty;
    public long Offset { get; set; } = -1;
    public CommandContext Context { get; set; } = new();

}