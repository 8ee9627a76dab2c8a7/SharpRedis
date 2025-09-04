using codecrafters_redis.Services;
using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Commands.Handlers;
using codecrafters_redis.src.Models;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var host = Host.CreateDefaultBuilder(args)
    .ConfigureServices((_, services) =>
    {
        services.AddSingleton(new RedisConfiguration(args));
        services.AddSingleton<RedisServer>();

        services.AddKeyedScoped<ICommand, EchoCommand>(EchoCommand.Name);
        services.AddKeyedScoped<ICommandHandler<EchoCommand>, EchoCommandHandler>("ECHO");
        services.AddKeyedScoped<ICommand, PingCommand>(PingCommand.Name);
        services.AddKeyedScoped<ICommandHandler<PingCommand>, PingCommandHandler>("PING");

        services.AddKeyedScoped<ICommand, GetCommand>(GetCommand.Name);
        services.AddKeyedScoped<ICommandHandler<GetCommand>, GetCommandHandler>("GET");
        services.AddKeyedScoped<ICommand, SetCommand>(SetCommand.Name);
        services.AddKeyedScoped<ICommandHandler<SetCommand>, SetCommandHandler>("SET");

        services.AddKeyedScoped<ICommandHandler<InfoCommand>>("INFO", (provider, key) =>
        {
            var config = provider.GetRequiredService<RedisConfiguration>();
            var logger = provider.GetRequiredService<ILogger<InfoCommandHandler>>();
            return new InfoCommandHandler(config.IsReplica, logger);
        });

        services.AddKeyedScoped<ICommandHandler<ReplicaOfCommand>>("REPLICAOF", (provider, key) =>
        {
            var logger = provider.GetRequiredService<ILogger<ReplicaOfCommandHandler>>();
            return new ReplicaOfCommandHandler(logger);
        });

        services.AddKeyedScoped<ICommandHandler<ReplConfCommand>, ReplConfHandler>("REPLCONF");
        services.AddKeyedScoped<ICommandHandler<PsyncCommand>, PsyncCommandHandler>("PSYNC");
    })
    .Build();

var serviceProvider = host.Services;
var redisServer = new RedisServer(serviceProvider.GetRequiredService<RedisConfiguration>(), serviceProvider);
await redisServer.Start();