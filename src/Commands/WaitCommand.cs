using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands;

public class WaitCommand : ICommand
{
    public const string Name = "WAIT";
    public string CommandType => Name;
    public int NumOfReplicas { get; set; } = 0;
    public int TimeOut { get; set; } = 0;
}
