using codecrafters_redis.src.Commands;
using Microsoft.Extensions.Logging;

namespace codecrafters_redis.src.Services.Factories
{
    public class ReplicaHandlerFactory
    {
        private readonly IRedisCommandService _commandService;
        private readonly CommandContextFactory _contextFactory;
        private readonly ILoggerFactory _loggerFactory;

        public ReplicaHandlerFactory(
            IRedisCommandService commandService,
            CommandContextFactory contextFactory,
            ILoggerFactory loggerFactory)
        {
            _loggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(_loggerFactory));
            _commandService = commandService ?? throw new ArgumentNullException(nameof(commandService));
            _contextFactory = contextFactory ?? throw new ArgumentNullException(nameof(contextFactory));
        }
        public ReplicaHandler CreateReplicaHandler(RedisConnection connection)
        {
            if (connection == null)
                throw new ArgumentNullException(nameof(connection));

            return new ReplicaHandler(
                connection: connection,
                commandProcessor: _commandService,
                factory: _contextFactory, 
                logger: _loggerFactory.CreateLogger<ReplicaHandler>()
            );
        }
    }
}