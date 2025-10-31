using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public class ReplConfCommand : ICommand
{
    public string CommandType => "REPLCONF";
    public string SubCommand { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
}