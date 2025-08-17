namespace codecrafters_redis.src.Commands
{
    public interface ICommandContextFactory
    {
        CommandContext CreateClientContext(RedisConnection connection);
        CommandContext CreateReplicaContext(RedisConnection connection);
    }
}