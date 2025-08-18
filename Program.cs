using Microsoft.Extensions.Hosting;
using codecrafters_redis.Services;
using Microsoft.Extensions.DependencyInjection;
using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Models;
using codecrafters_redis.src.Commands.Handlers;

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
    })
    .Build();

var serviceProvider = host.Services;
var redisServer = new RedisServer(serviceProvider.GetRequiredService<RedisConfiguration>(), serviceProvider);
await redisServer.Start();