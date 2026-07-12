using codecrafters_redis.src.Commands.Abstractions;

namespace codecrafters_redis.src.Commands
{
    public record EchoCommand : ICommand
    {
        public const string Name = "ECHO";
        public string CommandType => Name;
        public string Message { get; set; } = string.Empty;
    }
}
