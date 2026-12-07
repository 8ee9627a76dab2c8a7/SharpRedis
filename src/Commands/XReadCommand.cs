using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public class XReadCommand : ICommand
{
    public const string Name = "XREAD";
    public string CommandType => Name;
    public required IReadOnlyList<StreamReadRequest> Streams { get; init; }
    public int? Count { get; init; }
    /// <summary>
    /// Block timeout in milliseconds. 0 means block forever. Null means no blocking.
    /// </summary>
    public int? BlockMs { get; init; }
    public bool IsBlocking => BlockMs.HasValue;
}
