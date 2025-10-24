using codecrafters_redis.Services;
using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.Commands.Handlers;
using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.Models;
using codecrafters_redis.src.ReplicationManager;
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
        services.AddSingleton<IReplicationManager, ReplicationManager>();
        services.AddSingleton<SimpleEventBus>();
        services.AddSingleton<ICacheService, CacheService>();
        services.AddSingleton<RdbService>();

        services.AddSingleton<ICommandQueue, CommandQueueService>();

        // CQRS services
        services.AddSingleton<ICommandFactory, CommandFactory>();

        // Replication services
        services.AddSingleton<ReplicationService>();

        // Batch processor
        services.AddSingleton<CommandBatchProcessor>();

        // Main server
        services.AddSingleton<ClientHandlerFactory>();
        services.AddSingleton<ReplicaHandlerFactory>();
        services.AddSingleton<RedisServer>();

        // Handlers basiques
        services.AddSingleton<ICommandHandler<PingCommand>, PingCommandHandler>();
        services.AddKeyedSingleton<ICommandHandler<EchoCommand>>("ECHO", (sp, key) => {
            var logger = sp.GetRequiredService<ILogger<EchoCommandHandler>>();
            return new EchoCommandHandler(logger);
        });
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

        services.AddKeyedSingleton<ICommandHandler<PsyncCommand>>("PSYNC", (sp, key) =>
        {
            var replicationManager = sp.GetRequiredService<IReplicationManager>();
            var dispatcher = sp.GetRequiredService<ICommandDispatcher>();
            var rdbService = sp.GetRequiredService<RdbService>();
            var logger = sp.GetRequiredService<ILogger<PsyncCommandHandler>>();
            var loggerFactory = sp.GetRequiredService<ILoggerFactory>();

            return new PsyncCommandHandler(replicationManager, dispatcher,rdbService, logger, loggerFactory);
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