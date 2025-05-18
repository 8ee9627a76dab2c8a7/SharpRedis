using System.Net;
using System.Net.Sockets;
using codecrafters_redis.src.Models;
using codecrafters_redis.src.Services;

namespace codecrafters_redis.Services
{
    public class RedisServer
    {
        private readonly ServerConfig _config;
        private readonly ReplicationService _replicationService;
        private Socket? _listenSocket;

        public RedisServer(ServerConfig config)
        {
            _config = config;
            _replicationService = new ReplicationService();
        }

        public async Task StartReplicaAsync()
        {
            await _replicationService.ConnectToMasterAsync(_config.MasterHost!, _config.MasterPort!.Value);
        }

        public async Task StartAsync()
        {
            int port = _config.LocalPort ?? 6379;
            _listenSocket = new Socket(SocketType.Stream, ProtocolType.Tcp);
            _listenSocket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _listenSocket.Bind(new IPEndPoint(IPAddress.Any, port));
            _listenSocket.Listen(128);

            Console.WriteLine($"Server running on port {port}");

            await StartReceivingClientsAsync();
        }

        private async Task StartReceivingClientsAsync()
        {
            if (_listenSocket == null)
                throw new InvalidOperationException("Listen socket not initialized");

            while (true)
            {
                var client = await _listenSocket.AcceptAsync();
                Console.WriteLine($"Accepted connection from: {client.RemoteEndPoint}\r\n");

                var clientHandler = new ClientHandler(_config.IsReplica);
                _ = Task.Run(() => clientHandler.ProcessClientAsync(client));
            }
        }
    }
}