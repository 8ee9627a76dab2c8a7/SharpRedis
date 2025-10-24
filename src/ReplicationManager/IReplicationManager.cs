using codecrafters_redis.src.Services;

namespace codecrafters_redis.src.ReplicationManager;

public interface IReplicationManager
{
    bool IsReplicaAlreadyRegistered(string connectionId);
    void RegisterReplica(ReplicaHandler handler);
    void UnregisterReplica(ReplicaHandler handler);
    string GetReplicationId();
    int ConnectedReplicasCount { get; }
    Task CleanupDisconnectedReplicasAsync(CancellationToken cancellationToken = default);
}
