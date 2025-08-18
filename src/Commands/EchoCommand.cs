using codecrafters_redis.src.Protocol;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Commands
{
    public class EchoCommand : ICommand
    {
        public static string Name => "ECHO";
        public string CommandType => "ECHO";
        public string Message { get; set; } = string.Empty;
    }
}
