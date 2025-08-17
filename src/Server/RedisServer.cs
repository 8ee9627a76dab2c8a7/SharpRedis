//using codecrafters_redis.Services;
//using codecrafters_redis.src.Commands.Handlers;
//using codecrafters_redis.src.Commands;
//using codecrafters_redis.src.Models;
//using Microsoft.AspNetCore.Hosting.Server;
//using Microsoft.Extensions.DependencyInjection;

//namespace codecrafters_redis.src.Server
//{
//    public class Program
//    {
//        public static async Task Main(string[] args)
//        {
//            Console.WriteLine("Starting Redis-like server...");

//            var config = new RedisConfiguration(args);

//            var redisServer = new RedisServer(config);
//            using var cts = new CancellationTokenSource();
//            Console.CancelKeyPress += (_, e) =>
//            {
//                e.Cancel = true;
//                cts.Cancel();
//                Console.WriteLine("Shutdown requested...");
//            };

//            if (config.IsReplica)
//            {
//                Console.WriteLine($"Replica of {config.MasterHost}:{config.MasterPort}");
//                await redisServer.StartReplicaAsync(cts.Token);
//                Console.WriteLine($"Replica ready to receive connection");
//                await redisServer.StartAsync(cts.Token);
//            }
//            else
//            {
//                Console.WriteLine("Running as Master.");
//                try
//                {
//                    await redisServer.StartAsync(cts.Token);
//                }
//                catch (OperationCanceledException)
//                {
//                    Console.WriteLine("Server stopped gracefully");
//                }
//            }            
//        }
//    }
//}