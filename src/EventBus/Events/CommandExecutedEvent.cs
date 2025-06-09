using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.EventBus.Events
{
    public class CommandExecutedEvent
    {
        public string CommandName { get; set; }
        public List<string> Args { get; set; }
        public bool IsFromClient { get; set; }
    }
}
