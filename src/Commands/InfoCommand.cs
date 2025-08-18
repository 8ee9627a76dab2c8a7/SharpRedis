namespace codecrafters_redis.src.Commands;

public class InfoCommand : ICommand
{
    public static string Name => "INFO";
    public string CommandType => "INFO";
    public string? Section { get; set; }
}
