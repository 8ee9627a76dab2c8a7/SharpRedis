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

        services.AddKeyedScoped<ICommand, PingCommand>(PingCommand.Name);
        services.AddKeyedScoped<ICommandHandler<PingCommand>, PingCommandHandler>("PING");
    })
    .Build();

var redisServer = host.Services.GetRequiredService<RedisServer>();
await redisServer.Start();