namespace codecrafters_redis.src.Commands;

public class PingCommand : ICommand
{
    public static string Name => "PING";
    public string CommandType => "PING";
    public string? Message { get; set; }
}
