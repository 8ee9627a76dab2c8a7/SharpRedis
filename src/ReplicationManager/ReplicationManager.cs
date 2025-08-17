using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.EventBus.Events;
using codecrafters_redis.src.Services;

namespace codecrafters_redis.src.ReplicationManager
{
    public class ReplicationManager : IDisposable
    {
        private readonly List<ReplicaHandler> _connectedReplicas = new();
        private readonly SimpleEventBus _eventBus;
        private readonly CancellationTokenSource _cancellationTokenSource;
        private volatile bool _disposed = false;

        public ReplicationManager(SimpleEventBus eventBus)
        {
            _eventBus = eventBus;
            _cancellationTokenSource = new CancellationTokenSource();
            _eventBus.Subscribe(OnCommandExecuted);
        }

        public void RegisterReplica(ReplicaHandler handler)
        {
            if (_disposed) return;

            Console.WriteLine($"[TRACE] RegisterReplica called - Total replicas will be: {_connectedReplicas.Count + 1}");
            _connectedReplicas.Add(handler);
        }

        public void UnregisterReplica(ReplicaHandler handler)
        {
            _connectedReplicas.Remove(handler);
        }

        private async void OnCommandExecuted(object eventData)
        {
            if (_disposed || _cancellationTokenSource.Token.IsCancellationRequested)
                return;

            try
            {
                await ProcessCommandExecutedAsync(eventData, _cancellationTokenSource.Token);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] ReplicationManager error processing event: {ex.Message}");
            }
        }

        private async Task ProcessCommandExecutedAsync(object eventData, CancellationToken cancellationToken)
        {
            Console.WriteLine("[DEBUG] ReplicationManager received event");

            if (eventData is not CommandExecutedEvent evt)
                return;

            Console.WriteLine($"[DEBUG] Event: {evt.CommandName}, IsFromClient: {evt.IsFromClient}");

            if (!evt.IsFromClient)
                return;

            var replicasSnapshot = _connectedReplicas.ToList();
            Console.WriteLine($"[DEBUG] Propagating to {replicasSnapshot.Count} replicas");

            var propagationTasks = replicasSnapshot.Select(async replica =>
            {
                try
                {
                    // ✅ FIX 1: Correction de l'appel PropagateCommandAsync
                    // Assumer que evt.Args est List<string> et prendre tous sauf le premier
                    if (evt.Args != null && evt.Args.Count > 0)
                    {
                        // Si evt.Args contient [command, arg1, arg2, ...] 
                        var commandArgs = evt.Args.Skip(1).ToList(); // Prendre tout sauf le premier
                        await replica.PropagateCommandAsync(evt.CommandName, commandArgs, cancellationToken);
                    }
                    else
                    {
                        // Pas d'arguments
                        await replica.PropagateCommandAsync(evt.CommandName, new List<string>(), cancellationToken);
                    }
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    Console.WriteLine($"[DEBUG] Propagation cancelled to replica");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[ERROR] Failed to propagate to replica: {ex.Message}");
                }
            });

            try
            {
                await Task.WhenAll(propagationTasks);
                Console.WriteLine($"[DEBUG] Propagation completed to {replicasSnapshot.Count} replicas");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Error in batch propagation: {ex.Message}");
            }
        }

        public async Task CleanupDisconnectedReplicasAsync(CancellationToken cancellationToken = default)
        {
            // ✅ FIX 2: Commenté temporairement en attendant IsConnected sur ReplicaHandler
            var disconnectedReplicas = new List<ReplicaHandler>();

            // Méthode alternative : essayer de vérifier la connexion
            foreach (var replica in _connectedReplicas.ToList())
            {
                try
                {
                    // Test simple : si on ne peut pas accéder à la property, considérer comme déconnecté
                    if (replica != null) // Pour l'instant, juste vérifier null
                    {
                        // TODO: Quand ReplicaHandler aura IsConnected, utiliser:
                        // if (!replica.IsConnected) disconnectedReplicas.Add(replica);
                    }
                }
                catch
                {
                    disconnectedReplicas.Add(replica);
                }
            }

            foreach (var replica in disconnectedReplicas)
            {
                Console.WriteLine($"[DEBUG] Removing disconnected replica");
                UnregisterReplica(replica);

                try
                {
                    replica.Dispose();
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[ERROR] Error disposing replica: {ex.Message}");
                }
            }

            if (disconnectedReplicas.Count > 0)
            {
                Console.WriteLine($"[DEBUG] Cleaned up {disconnectedReplicas.Count} disconnected replicas");
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            Console.WriteLine("[DEBUG] Disposing ReplicationManager");

            try
            {
                _cancellationTokenSource.Cancel();

                foreach (var replica in _connectedReplicas.ToList())
                {
                    try
                    {
                        replica.Dispose();
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"[ERROR] Error disposing replica: {ex.Message}");
                    }
                }

                _connectedReplicas.Clear();
            }
            finally
            {
                _cancellationTokenSource.Dispose();
            }
        }

        public int ConnectedReplicasCount => _connectedReplicas.Count;
        public bool IsDisposed => _disposed;
    }
}