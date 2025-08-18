namespace codecrafters_redis.src.Commands;

public class GetCommand : ICommand
{
    public static string Name => "GET";
    public string CommandType => "GET";
    public string Key { get; set; } = string.Empty;
    public CommandContext Context { get; set; } = new();
    
}
