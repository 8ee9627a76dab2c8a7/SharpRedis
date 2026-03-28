using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public class XRangeCommand : ICommand
{
    public string? CommandType => "XRANGE";
    public int? Count;
    public string? StreamKey { get; set; }
    public string? StartId { get; set; }
    public string? EndId { get; set; }
}