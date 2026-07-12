
using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public class TypeCommand : ICommand
{
    public const string Name = "TYPE";
    public string CommandType => Name;

    private const string None = "none";

    public string Key { get; init; }
}
