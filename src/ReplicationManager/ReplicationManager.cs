using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.EventBus.Events;
using codecrafters_redis.src.Services;
using Microsoft.Extensions.Logging;
using System.Collections.Concurrent;

namespace codecrafters_redis.src.ReplicationManager;

public class ReplicationManager : IReplicationManager, IDisposable
{
    private readonly ConcurrentBag<ReplicaHandler> _connectedReplicas = new();
    private readonly ILogger<ReplicationManager> _logger;
    private readonly SimpleEventBus _eventBus;
    private readonly CancellationTokenSource _cancellationTokenSource;
    private volatile bool _disposed = false;
    private readonly string _replicationId;
    public int ConnectedReplicasCount => _connectedReplicas.Count;
    public bool IsDisposed => _disposed;

    public ReplicationManager(
       SimpleEventBus eventBus,
       ILogger<ReplicationManager> logger)
    {
        _eventBus = eventBus ?? throw new ArgumentNullException(nameof(eventBus));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _cancellationTokenSource = new CancellationTokenSource();
        _replicationId = "8371b4fb1155b71f4a04d3e1bc3e18c4a990aeeb";
        _eventBus.Subscribe(OnCommandExecuted);
        _logger.LogInformation("ReplicationManager initialized with ID: {ReplicationId}", _replicationId);
    }

    public string GetReplicationId() => _replicationId;

    public void RegisterReplica(ReplicaHandler handler)
    {
        if (_disposed)
        {
            _logger.LogWarning("Attempted to register replica on disposed ReplicationManager");
            return;
        }

        if (handler == null)
        {
            _logger.LogWarning("Attempted to register null replica handler");
            return;
        }

        _connectedReplicas.Add(handler);

        _logger.LogInformation(
            "Replica {ConnectionId} registered. Total replicas: {Count}",
            handler.ConnectionId,
            _connectedReplicas.Count);
    }

    public void UnregisterReplica(ReplicaHandler handler)
    {
        if (handler == null) return;
        var remaining = _connectedReplicas.Where(r => r.ConnectionId != handler.ConnectionId).ToList();

        _connectedReplicas.Clear();
        foreach (var replica in remaining)
        {
            _connectedReplicas.Add(replica);
        }

        _logger.LogInformation(
            "Replica {ConnectionId} unregistered. Remaining replicas: {Count}",
            handler.ConnectionId,
            _connectedReplicas.Count);
    }

    public bool IsReplicaAlreadyRegistered(string connectionId)
    {
        var isRegistered = _connectedReplicas.Any(r => r.ConnectionId == connectionId);

        _logger.LogDebug(
            "Checking if replica {ConnectionId} is registered: {IsRegistered}",
            connectionId,
            isRegistered);

        return isRegistered;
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
            _logger.LogError($"[ERROR] ReplicationManager error processing event: {ex.Message}");
        }
    }

    private async Task ProcessCommandExecutedAsync(object eventData, CancellationToken cancellationToken)
    {
        _logger.LogDebug("[DEBUG] ReplicationManager received event");

        if (eventData is not CommandExecutedEvent evt)
            return;

        _logger.LogDebug($"[DEBUG] Event: {evt.CommandName}, IsFromClient: {evt.IsFromClient}");

        if (!evt.IsFromClient)
        {
            _logger.LogDebug("Skipping replication for command from replica");
            return;
        }

        var replicasSnapshot = _connectedReplicas.ToList();
        _logger.LogDebug($"[DEBUG] Propagating to {replicasSnapshot.Count} replicas");

        var propagationTasks = replicasSnapshot.Select(async replica =>
        {
            try
            {
                if (evt.Args != null && evt.Args.Count > 0)
                {
                    await replica.PropagateCommandAsync(evt.CommandName, evt.Args, cancellationToken);
                }
                else
                {
                    await replica.PropagateCommandAsync(evt.CommandName, new List<string>(), cancellationToken);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _logger.LogDebug($"[DEBUG] Propagation cancelled to replica");
            }
            catch (Exception ex)
            {
                _logger.LogError($"[ERROR] Failed to propagate to replica: {ex.Message}");
            }
        });

        try
        {
            await Task.WhenAll(propagationTasks);
            _logger.LogDebug($"[DEBUG] Propagation completed to {replicasSnapshot.Count} replicas");
        }
        catch (Exception ex)
        {
            _logger.LogError($"[ERROR] Error in batch propagation: {ex.Message}");
        }
    }

    public async Task CleanupDisconnectedReplicasAsync(CancellationToken cancellationToken = default)
    {
        var disconnectedReplicas = new List<ReplicaHandler>();

        foreach (var replica in _connectedReplicas.ToList())
        {
            try
            {
                if (replica == null || !replica.IsConnected)
                {
                    disconnectedReplicas.Add(replica);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error checking replica connection status");
                disconnectedReplicas.Add(replica);
            }
        }

        foreach (var replica in disconnectedReplicas)
        {
            _logger.LogInformation("Removing disconnected replica {ConnectionId}", replica?.ConnectionId ?? "unknown");

            if (replica != null)
            {
                UnregisterReplica(replica);

                try
                {
                    replica.Dispose();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error disposing replica {ConnectionId}", replica.ConnectionId);
                }
            }
        }

        if (disconnectedReplicas.Count > 0)
        {
            _logger.LogInformation("Cleaned up {Count} disconnected replicas", disconnectedReplicas.Count);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        _logger.LogInformation("Disposing ReplicationManager...");

        try
        {
            _eventBus.Unsubscribe(OnCommandExecuted);

            _cancellationTokenSource.Cancel();

            foreach (var replica in _connectedReplicas.ToList())
            {
                try
                {
                    replica.Dispose();
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Error disposing replica {ConnectionId}", replica?.ConnectionId ?? "unknown");
                }
            }

            _connectedReplicas.Clear();
        }
        finally
        {
            _cancellationTokenSource.Dispose();
            _logger.LogInformation("ReplicationManager disposed");
        }
    }
}