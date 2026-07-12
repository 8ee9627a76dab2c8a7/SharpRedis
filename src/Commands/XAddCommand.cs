using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public class XAddCommand : ICommand
{
    public const string Name = "XADD";
    public string CommandType => Name;
    private const int MinRequiredArgs = 4;
    public string StreamKey { get; set; }
    public string EntryId { get; set; }
    public List<string> FieldValues { get; set; }

}
