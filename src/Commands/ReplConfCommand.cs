using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.Protocol;

namespace codecrafters_redis.src.Commands
{
    public class ReplConfCommand : ICommand
    {
        public const string Name = "REPLCONF";
        public string CommandType => Name;
        public string SubCommand { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }
}