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
        services.AddSingleton<SimpleEventBus>();
        services.AddSingleton<ICacheService, CacheService>();
        services.AddSingleton<RdbService>();
        services.AddSingleton<ICommandQueue, CommandQueueService>();

        // CQRS services
        services.AddSingleton<ICommandFactory, CommandFactory>();
        services.AddSingleton<ICommandDispatcher, CommandDispatcher>();

        // Replication services
        services.AddSingleton<IReplicationManager, ReplicationManager>();
        services.AddSingleton<ReplicationService>();

        // Batch processor
        services.AddSingleton<CommandBatchProcessor>();

        // Factories
        services.AddSingleton<ClientHandlerFactory>();
        services.AddSingleton<ReplicaHandlerFactory>();

        // Main server
        services.AddSingleton<RedisServer>();

        services.AddKeyedSingleton<ICommandHandler>("PING",
    (sp, key) => new PingCommandHandler(sp.GetRequiredService<ILogger<PingCommandHandler>>()));

        services.AddKeyedSingleton<ICommandHandler>("ECHO",
            (sp, key) => new EchoCommandHandler(sp.GetRequiredService<ILogger<EchoCommandHandler>>()));

        services.AddKeyedSingleton<ICommandHandler>("GET",
            (sp, key) => sp.GetRequiredService<GetCommandHandler>());

        services.AddKeyedSingleton<ICommandHandler>("SET",
            (sp, key) => sp.GetRequiredService<SetCommandHandler>());

        services.AddKeyedSingleton<ICommandHandler>("INFO",
            (sp, key) =>
            {
                var config = sp.GetRequiredService<RedisConfiguration>();
                var logger = sp.GetRequiredService<ILogger<InfoCommandHandler>>();
                return new InfoCommandHandler(config.IsReplica, logger);
            });

        services.AddKeyedSingleton<ICommandHandler>("REPLICAOF",
            (sp, key) => sp.GetRequiredService<ReplicaOfCommandHandler>());

        services.AddKeyedSingleton<ICommandHandler>("REPLCONF",
            (sp, key) => sp.GetRequiredService<ReplConfHandler>());

        services.AddKeyedSingleton<ICommandHandler>("PSYNC",
            (sp, key) =>
            {
                var replicationManager = sp.GetRequiredService<IReplicationManager>();
                var dispatcher = sp.GetRequiredService<ICommandDispatcher>();
                var rdbService = sp.GetRequiredService<RdbService>();
                var logger = sp.GetRequiredService<ILogger<PsyncCommandHandler>>();
                var loggerFactory = sp.GetRequiredService<ILoggerFactory>();
                return new PsyncCommandHandler(replicationManager, dispatcher, rdbService, logger, loggerFactory);
            });

        // Enregistrez les handlers concrets pour injection
        services.AddSingleton<GetCommandHandler>();
        services.AddSingleton<SetCommandHandler>();
        services.AddSingleton<ReplicaOfCommandHandler>();
        services.AddSingleton<ReplConfHandler>();

        // Logging
        services.AddLogging();
    })
    .Build();

try
{
    var serviceProvider = host.Services;
    var testHandler = serviceProvider.GetKeyedService<ICommandHandler>("PING");
    Console.WriteLine($"[TEST] Handler for PING: {(testHandler == null ? "NULL ❌" : "OK ✅")}");
    Console.WriteLine($"[TEST] Handler type: {testHandler?.GetType().Name ?? "N/A"}");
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