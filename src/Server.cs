using codecrafters_redis.Services;
using codecrafters_redis.src.Models;
using Microsoft.AspNetCore.Hosting.Server;

namespace codecrafters_redis
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            Console.WriteLine("Starting Redis-like server...");

            var config = ParseArgs(args);

            var redisServer = new RedisServer(config);

            // Start as master or replica
            if (config.IsReplica)
            {
                Console.WriteLine($"Replica of {config.MasterHost}:{config.MasterPort}");
                await redisServer.StartReplicaAsync();
                Console.WriteLine($"Replica ready to receive connection");
                await redisServer.StartAsync();
            }
            else
            {
                Console.WriteLine("Running as Master.");
                // Start listening for connections
                await redisServer.StartAsync();
            }            
        }

        private static ServerConfig ParseArgs(string[] args)
        {
            int? localPort = null;
            string? masterHost = null;
            int? masterPort = null;

            Console.WriteLine("Arguments reçus:");
            for (int i = 0; i < args.Length; i++)
            {
                Console.WriteLine($"args[{i}] = {args[i]}");
            }

            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--port" && i + 1 < args.Length && int.TryParse(args[i + 1], out int configPort))
                {
                    localPort = configPort;
                    Console.WriteLine($"Port local configuré: {localPort}");
                }

                if (args[i] == "--replicaof" && i + 1 < args.Length)
                {
                    string[] replicaInfo;
                    // Vérifie si le host et le port sont dans le même argument ou séparés
                    if (args[i + 1].Contains(" "))
                    {
                        // Format: "localhost 6379"
                        replicaInfo = args[i + 1].Split(' ');
                    }
                    else if (i + 2 < args.Length)
                    {
                        // Format: "localhost" "6379"
                        replicaInfo = new[] { args[i + 1], args[i + 2] };
                    }
                    else
                    {
                        continue;
                    }

                    if (replicaInfo.Length == 2)
                    {
                        masterHost = replicaInfo[0];

                        // Special case for development environment
                        //if (masterHost.Equals("masterhost", StringComparison.OrdinalIgnoreCase))
                        //{
                        //    Console.WriteLine("Development environment detected. Converting 'masterhost' to 'localhost'");
                        //    masterHost = "localhost";
                        //}

                        if (int.TryParse(replicaInfo[1], out int masterConfigPort))
                        {
                            masterPort = masterConfigPort;
                        }
                        Console.WriteLine($"Configuration replica - Host: {masterHost}, Port: {masterPort}");
                    }
                }
            }

            var config = new ServerConfig(localPort, masterHost, masterPort);
            Console.WriteLine($"Configuration finale - IsReplica: {config.IsReplica}, MasterHost: {config.MasterHost}, MasterPort: {config.MasterPort}");

            return config;
        }
    }
}