using codecrafters_redis.src.Transport;
using Microsoft.AspNetCore.Server.Kestrel.Transport.Abstractions.Internal;
using System.Net;
using System.Net.Sockets;

namespace codecrafters_redis.src.Commands
{
    public class CommandContext
    {
        public bool IsFromClient { get; set; } = true;
        public Socket? Socket { get; set; }
        public EndPoint? RemoteEndPoint { get; set; }
        public string? ConnectionId { get; set; }
        public RedisConnection? RedisConnection { get; set; } 
    }
}