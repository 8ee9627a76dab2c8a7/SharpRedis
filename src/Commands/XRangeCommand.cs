using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public record StreamReadRequest(string? StreamKey, string? StartId);
public class XRangeCommand : ICommand
{
    public const string Name = "XRANGE";
    public string CommandType => Name;
    public int? Count { get; init; }
    public required StreamReadRequest StreamReadRequest { get; set; }
    //public string? StreamKey { get; init; }
    //public string? StartId { get; init; }
    public string? EndId { get; init; }
}