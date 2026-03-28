using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public class XReadCommand : ICommand
{
    public string CommandType => "XREAD";
    public string? StreamKey { get; set; }
    public string? StartId { get; set; }
}
