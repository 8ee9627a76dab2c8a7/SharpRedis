
using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public class TypeCommand : ICommand
{
    public string CommandType => "TYPE";

    private const string None = "none";

    public string Key { get; init; }
}
