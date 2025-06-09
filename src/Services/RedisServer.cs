using System.Net;
using System.Net.Sockets;
using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.Models;
using codecrafters_redis.src.ReplicationManager;
using codecrafters_redis.src.Services;

namespace codecrafters_redis.Services
{
    public class RedisServer
    {
        private readonly ServerConfig _config;
        private readonly ReplicationService _replicationService;
        private readonly ReplicationManager _replicationManager;
        private readonly SimpleEventBus _eventBus;
        private Socket? _listenSocket;

        public RedisServer(ServerConfig config)
        {
            _config = config;
            _replicationService = new ReplicationService();
            _eventBus = new SimpleEventBus();
            _replicationManager = new ReplicationManager(_eventBus);
        }

        public async Task StartReplicaAsync()
        {
            await _replicationService.ConnectToMasterAsync(_config.MasterHost!, _config.MasterPort!.Value, _config.LocalPort!.Value);
        }

        public async Task StartAsync()
        {
            int port = _config.LocalPort ?? 6379;
            Console.WriteLine($"[DEBUG] StartAsync() called - IsReplica: {_config.IsReplica}, Port: {port}");

            _listenSocket = new Socket(SocketType.Stream, ProtocolType.Tcp);
            _listenSocket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _listenSocket.Bind(new IPEndPoint(IPAddress.Any, port));
            _listenSocket.Listen(128);
            Console.WriteLine($"Server running on port {port}");

            Console.WriteLine("[DEBUG] About to call StartReceivingClientsAsync()");
            await StartReceivingClientsAsync();
        }

        private async Task StartReceivingClientsAsync()
        {
            if (_listenSocket == null)
                throw new InvalidOperationException("Listen socket not initialized");

            while (true)
            {
                Console.WriteLine("[DEBUG] Waiting for client connection...");
                var client = await _listenSocket.AcceptAsync();
                Console.WriteLine($"[TRACE] New connection: {client.RemoteEndPoint} → {client.LocalEndPoint}");

                var connection = new RedisConnection(client);
                var clientHandler = new ClientHandler(_config.IsReplica, _eventBus);
                _ = Task.Run(async () =>
                {
                    bool needsReplicaTransition = await clientHandler.ProcessClientAsync(connection);

                    // Si ClientHandler termine (PSYNC), passer en mode réplica
                    if (needsReplicaTransition  && connection.IsConnected)
                    {
                        var replicaHandler = new ReplicaHandler(_config.IsReplica, connection, _eventBus);
                        _replicationManager.RegisterReplica(replicaHandler);
                        await replicaHandler.ProcessReplicaAsync();
                    }
                });


            }
        }
    }
}