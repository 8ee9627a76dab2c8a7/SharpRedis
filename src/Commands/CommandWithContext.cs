using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Commands;

public class CommandWithContext
{
    public List<string>? Command { get; set; }
    public RedisConnection? Connection { get; set; }
    public bool IsFromClient { get; set; }
}
