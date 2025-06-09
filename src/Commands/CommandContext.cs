using System.Net.Sockets;

namespace codecrafters_redis.src.Commands
{
    public class CommandContext
    {
        public bool IsFromClient { get; set; }
        public Socket? Socket { get; set; }
        public string? ConnectionId { get; set; }

        public static CommandContext FromClient(Socket socket)
            => new() { IsFromClient = true, Socket = socket };

        public static CommandContext FromReplica(Socket socket)
            => new() { IsFromClient = false, Socket = socket };
    }
}