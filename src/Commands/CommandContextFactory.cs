namespace codecrafters_redis.src.Commands
{
    public class CommandContextFactory : ICommandContextFactory
    {
        public CommandContext CreateClientContext(RedisConnection connection)
        {
            return new CommandContext
            {
                ConnectionId = connection.ConnectionId,
                IsFromClient = true,
                RemoteEndPoint = connection.GetRemoteEndPoint(),
                RedisConnection = connection
            };
        }

        public CommandContext CreateReplicaContext(RedisConnection connection)
        {
            return new CommandContext
            {
                ConnectionId = connection.ConnectionId,
                IsFromClient = false,
                RemoteEndPoint = connection.GetRemoteEndPoint(),
                RedisConnection = connection
            };
        }
    }
}
