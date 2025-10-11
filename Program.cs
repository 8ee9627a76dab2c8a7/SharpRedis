using codecrafters_redis.Services;
using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Commands.Handlers;
using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.Models;
using codecrafters_redis.src.Replication;
using codecrafters_redis.src.Server;
using codecrafters_redis.src.Services;
using codecrafters_redis.src.Services.factories;
using codecrafters_redis.src.Services.Factories;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var host = Host.CreateDefaultBuilder(args)
    .ConfigureServices((_, services) =>
    {
        // Configuration core
        services.AddSingleton(new RedisConfiguration(args));

        // Infrastructure services
        services.AddSingleton<SimpleEventBus>();
        services.AddSingleton<ICommandContextFactory>(provider =>
            provider.GetRequiredService<CommandContextFactory>());
        services.AddSingleton<CommandContextFactory>();
        services.AddSingleton<ICacheService, CacheService>();
        services.AddSingleton<RdbService>();

        services.AddSingleton<ICommandQueue>(CommandQueueService.Instance);

        // CQRS services
        services.AddSingleton<ICommandFactory, RedisCommandFactory>();

        services.AddSingleton<IRedisCommandService>(provider =>
        {
            var config = provider.GetRequiredService<RedisConfiguration>();
            var serviceProvider = provider;
            var commandFactory = provider.GetService<ICommandFactory>();
            var eventBus = provider.GetService<SimpleEventBus>();
            var logger = provider.GetService<ILogger<RedisCommandService>>();

            return new RedisCommandService(
                isReplica: config.IsReplica,
                serviceProvider: serviceProvider,
                commandFactory: commandFactory
            );
        });

        // Replication services
        services.AddSingleton<ReplicationService>();
        services.AddSingleton<ReplicationManager>();

        // Batch processor
        services.AddSingleton<CommandBatchProcessor>(provider =>
        {
            var queue = provider.GetRequiredService<ICommandQueue>();
            var commandService = provider.GetRequiredService<IRedisCommandService>();
            var contextFactory = provider.GetRequiredService<ICommandContextFactory>();
            return new CommandBatchProcessor(queue, commandService, contextFactory);
        });

        // Main server
        services.AddSingleton<ClientHandlerFactory>();
        services.AddSingleton<ReplicaHandlerFactory>();
        services.AddSingleton<RedisServer>();

        // Handlers basiques
        services.AddSingleton<ICommandHandler<PingCommand>, PingCommandHandler>();
        services.AddSingleton<ICommandHandler<EchoCommand>, EchoCommandHandler>();
        services.AddSingleton<ICommandHandler<GetCommand>, GetCommandHandler>();
        services.AddSingleton<ICommandHandler<SetCommand>, SetCommandHandler>();

        services.AddSingleton<ICommandHandler<InfoCommand>>(provider =>
        {
            var config = provider.GetRequiredService<RedisConfiguration>();
            var logger = provider.GetRequiredService<ILogger<InfoCommandHandler>>();
            return new InfoCommandHandler(config.IsReplica, logger);
        });

        services.AddSingleton<ICommandHandler<ReplicaOfCommand>, ReplicaOfCommandHandler>();

        services.AddSingleton<ICommandHandler<ReplConfCommand>, ReplConfHandler>();

        services.AddSingleton<ICommandHandler<PsyncCommand>>(provider =>
        {
            var replicationManager = provider.GetRequiredService<ReplicationManager>();
            var commandService = provider.GetRequiredService<IRedisCommandService>();
            var contextFactory = provider.GetRequiredService<CommandContextFactory>();
            var rdbService = provider.GetRequiredService<RdbService>();
            var logger = provider.GetRequiredService<ILogger<PsyncCommandHandler>>();

            return new PsyncCommandHandler(replicationManager, commandService, contextFactory, rdbService, logger);
        });

        // Logging minimal
        services.AddLogging();
    })
    .Build();

try
{
    var serviceProvider = host.Services;
    var logger = serviceProvider.GetRequiredService<ILogger<Program>>();

    logger.LogInformation("Starting Redis Server with CQRS Architecture");

    var redisServer = serviceProvider.GetRequiredService<RedisServer>();
    await redisServer.Start();
}
catch (Exception ex)
{
    var logger = host.Services.GetService<ILogger<Program>>();
    logger?.LogCritical(ex, "Failed to start Redis Server");
    throw;
}