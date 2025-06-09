using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.EventBus.Events;
using codecrafters_redis.src.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.ReplicationManager
{
    public class ReplicationManager
    {
        private readonly List<ReplicaHandler> _connectedReplicas = new();
        private readonly SimpleEventBus _eventBus;

        public ReplicationManager(SimpleEventBus eventBus)
        {
            _eventBus = eventBus;
            _eventBus.Subscribe(OnCommandExecuted);
        }

        public void RegisterReplica(ReplicaHandler handler) 
        {
            Console.WriteLine($"[TRACE] RegisterReplica called - Total replicas will be: {_connectedReplicas.Count + 1}");
            _connectedReplicas.Add(handler);
        }
        public void UnregisterReplica(ReplicaHandler handler) 
        {
            _connectedReplicas.Remove(handler);
        }
        private async void OnCommandExecuted(object eventData) 
        {
            Console.WriteLine("[DEBUG] ReplicationManager received event");
            if (eventData is CommandExecutedEvent evt) 
            {
                Console.WriteLine($"[DEBUG] Event: {evt.CommandName}, IsFromClient: {evt.IsFromClient}");
                if (evt.IsFromClient)
                {
                    foreach (var currentReplica in _connectedReplicas)
                    {
                        Console.WriteLine($"[DEBUG] Propagating to {_connectedReplicas.Count} replicas");
                        
                        await currentReplica.PropagateCommandAsync(evt.CommandName, evt.Args);
                        
                        Console.WriteLine($"[DEBUG] After propagate to {_connectedReplicas.Count} replicas");
                    }
                }
            }
        }
    }
}
