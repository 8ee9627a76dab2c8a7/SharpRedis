using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public record GetCommand : ICommand
{
    public const string Name = "GET";
    public string CommandType => Name;
    public string Key { get; set; } = string.Empty;    
}
