using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public class ConfigGetCommand : ICommand
{
    public const string Name = "CONFIG";
    public string CommandType => Name;
    public string SubCommand { get; set; } = string.Empty;
    public string Parameter { get; set; } = string.Empty;
}
