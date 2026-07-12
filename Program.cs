using codecrafters_redis.Services;
using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Commands.Abstractions;
using codecrafters_redis.src.Commands.Handlers;
using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.Models;
using codecrafters_redis.src.Replication;
using codecrafters_redis.src.ReplicationManager;
using codecrafters_redis.src.Server;
using codecrafters_redis.src.Services;
using codecrafters_redis.src.Services.factories;
using codecrafters_redis.src.Services.Factories;
using codecrafters_redis.src.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var host = Host.CreateDefaultBuilder(args)
    .ConfigureServices((_, services) =>
    {
        // Configuration core
        var config = new RedisConfiguration(args);
        services.AddSingleton<IRedisConfiguration>(config);
        services.AddSingleton(config);

        // Configure Database
        services.AddSingleton<IInMemoryStorage, InMemoryStorage>();

        // Infrastructure services
        services.AddSingleton<SimpleEventBus>();
        services.AddSingleton<ReplicaState>();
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

        // Command Handlers
        services.AddKeyedSingleton<ICommandHandler, PingCommandHandler>(PingCommand.Name);

        services.AddKeyedSingleton<ICommandHandler, EchoCommandHandler>(EchoCommand.Name);

        services.AddKeyedSingleton<ICommandHandler, GetCommandHandler>(GetCommand.Name);

        services.AddKeyedSingleton<ICommandHandler, SetCommandHandler>(SetCommand.Name);

        services.AddKeyedSingleton<ICommandHandler, InfoCommandHandler>(InfoCommand.Name);
        services.AddKeyedSingleton<ICommandHandler, ReplicaOfCommandHandler>(ReplicaOfCommand.Name);

        services.AddKeyedSingleton<ICommandHandler, ReplConfHandler>(ReplConfCommand.Name);

        services.AddKeyedSingleton<ICommandHandler, PsyncCommandHandler>(PsyncCommand.Name);

        services.AddKeyedSingleton<ICommandHandler, WaitCommandHandler>(WaitCommand.Name);

        services.AddKeyedSingleton<ICommandHandler, ConfigGetCommandHandler>(ConfigGetCommand.Name);

        services.AddKeyedSingleton<ICommandHandler, KeysCommandHandler>(KeysCommand.Name);

        services.AddKeyedSingleton<ICommandHandler, TypeCommandHandler>(TypeCommand.Name);

        services.AddKeyedSingleton<ICommandHandler, XAddCommandHandler>(XAddCommand.Name);

        services.AddKeyedSingleton<ICommandHandler, XRangeCommandHandler>(XRangeCommand.Name);
        services.AddKeyedSingleton<ICommandHandler, XReadCommandHandler>(XReadCommand.Name);

        services.AddLogging();
    })
    .Build();

var storage = host.Services.GetRequiredService<IInMemoryStorage>();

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
