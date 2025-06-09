using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.EventBus
{
    public class SimpleEventBus
    {
        private readonly List<Action<Object>> _handlers = new();

        public void Subscribe(Action<Object> handler)
        {
            _handlers.Add(handler);
        }

        public void Publish(Object eventData)
        {
            foreach (var handler in _handlers)
            {
                handler(eventData);
            }
        }
    }
}
