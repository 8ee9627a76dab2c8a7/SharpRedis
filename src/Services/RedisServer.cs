using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;
using System.Threading;
using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.Models;
using codecrafters_redis.src.ReplicationManager;
using codecrafters_redis.src.Services;
using codecrafters_redis.src.Transport;
using Microsoft.Extensions.DependencyInjection;

namespace codecrafters_redis.Services;

public class RedisServer
{
    private readonly RedisConfiguration _config;
    private readonly ReplicationService _replicationService;
    private readonly ReplicationManager _replicationManager;
    private readonly CommandBatchProcessor _batchProcessor;
    private readonly SimpleEventBus _eventBus;
    private Socket? _listenSocket;
    private readonly Channel<ConnectionTask> _connectionHandlerChannel;
    private readonly CancellationTokenSource _cancellationTokenSource;
    private readonly IServiceProvider? _serviceProvider;

    public RedisServer(RedisConfiguration config, IServiceProvider? serviceProvider)
    {
        _config = config;
        _cancellationTokenSource = new CancellationTokenSource();
        _eventBus = new SimpleEventBus();
        _replicationService = new ReplicationService(_eventBus, CommandQueueService.Instance);
        _replicationManager = new ReplicationManager(_eventBus);
        _batchProcessor = new CommandBatchProcessor();

        _connectionHandlerChannel = Channel.CreateBounded<ConnectionTask>(
            new BoundedChannelOptions(1000)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = true
            });
        Console.WriteLine($"[DEBUG] RedisServer initialized - IsReplica: {_config.IsReplica}, Port: {_config.LocalPort}");
        _serviceProvider = serviceProvider;
    }

    public async Task Start()
    {
        var cancellationToken = _cancellationTokenSource.Token;

        if (_config.IsReplica)
        {
            Console.WriteLine($"Starting as Replica of {_config.MasterHost}:{_config.MasterPort}");
            await StartReplicaConnectionAsync(cancellationToken);

            Console.WriteLine($"Replica connected to master, now listening on port {_config.LocalPort}");
            await StartServerListeningAsync(cancellationToken);
        }
        else
        {
            Console.WriteLine($"Starting as Master on port {_config.LocalPort}");
            await StartServerListeningAsync(cancellationToken);
        }
    }

    private async Task StartReplicaConnectionAsync(CancellationToken cancellationToken)
    {
        try
        {
            Console.WriteLine($"[DEBUG] Connecting to master at {_config.MasterHost}:{_config.MasterPort}");
            await _replicationService.ConnectToMasterAsync(
                _config.MasterHost!,
                _config.MasterPort!.Value,
                _config.LocalPort,
                cancellationToken);
            Console.WriteLine("[DEBUG] Successfully connected to master");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] Failed to connect to master: {ex.Message}");
            throw;
        }
    }

    private async Task StartServerListeningAsync(CancellationToken cancellationToken)
    {
        InitializeListenSocket();
        var tasks = new List<Task>
        {
            StartListening(cancellationToken),
            HandleConnections(cancellationToken)
        };

        Console.WriteLine($"[DEBUG] Server listening on port {_config.LocalPort}");
        await Task.WhenAll(tasks);
    }

    private void InitializeListenSocket()
    {
        _batchProcessor.Start();
        _listenSocket = new Socket(SocketType.Stream, ProtocolType.Tcp);
        _listenSocket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        _listenSocket.Bind(new IPEndPoint(IPAddress.Any, _config.LocalPort));
        _listenSocket.Listen(128);

        Console.WriteLine($"Server bound to port {_config.LocalPort}");
    }

    private async Task HandleConnections(CancellationToken cancellationToken)
    {
        Console.WriteLine("[DEBUG] HandleConnections Consumer started");
        try
        {
            await foreach (var connectionTask in _connectionHandlerChannel.Reader.ReadAllAsync(cancellationToken))
            {
                Console.WriteLine("[DEBUG] HandleConnections received a ConnectionTask");

                if (connectionTask.Task.IsCompleted)
                {
                    var shouldConnectionContinue = await connectionTask.Task;
                    Console.WriteLine($"[DEBUG] ConnectionTask completed with result: {shouldConnectionContinue}");

                    if (shouldConnectionContinue)
                    {
                        var clientHandler = new ClientHandler(_config.IsReplica, _eventBus, _serviceProvider);
                        var newTask = clientHandler.ProcessSingleCommandAsync(connectionTask.Connection, cancellationToken);
                        var newConnectionTask = new ConnectionTask(connectionTask.Connection, newTask);
                        await _connectionHandlerChannel.Writer.WriteAsync(newConnectionTask, cancellationToken);
                    }
                    else
                    {
                        Console.WriteLine($"[DEBUG] Connection {connectionTask.Connection.ConnectionId} ended");
                    }
                }
                else if (connectionTask.Task.IsFaulted || connectionTask.Task.IsCanceled)
                {
                    Console.WriteLine($"[DEBUG] ConnectionTask failed or cancelled, not requeuing");
                }
                else
                {
                    // Task en cours, remettre avec délai
                    await Task.Delay(100, cancellationToken);
                    await _connectionHandlerChannel.Writer.WriteAsync(connectionTask, cancellationToken);
                }
            }
        }
        catch (OperationCanceledException)
        {
            Console.WriteLine("[DEBUG] HandleConnections cancelled");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] HandleConnections error: {ex.Message}");
        }
    }

    private async Task StartListening(CancellationToken cancellationToken)
    {
        if (_listenSocket == null)
            throw new InvalidOperationException("Listen socket not initialized");

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                Console.WriteLine("[DEBUG] Waiting for client connection...");
                var client = await _listenSocket.AcceptAsync(cancellationToken);
                Console.WriteLine($"[TRACE] New connection: {client.RemoteEndPoint} → {client.LocalEndPoint}");

                var transport = new SocketTransport(client);
                transport.Start();

                var connection = new RedisConnection(transport);
                var clientHandler = new ClientHandler(_config.IsReplica, _eventBus, _serviceProvider);

                var handlerTask = clientHandler.ProcessSingleCommandAsync(connection, cancellationToken);
                var connectionTask = new ConnectionTask(connection, handlerTask);
                await _connectionHandlerChannel.Writer.WriteAsync(connectionTask, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Console.WriteLine("[DEBUG] StartListening cancelled");
        }
        catch (ObjectDisposedException)
        {
            Console.WriteLine("[DEBUG] StartListening stopped - socket disposed");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] StartListening error: {ex.Message}");
        }
    }

    [Obsolete("Use Start() instead")]
    public async Task StartReplicaAsync(CancellationToken cancellationToken)
    {
        await StartReplicaConnectionAsync(cancellationToken);
    }

    [Obsolete("Use Start() instead")]
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await StartServerListeningAsync(cancellationToken);
    }

    private record ConnectionTask(RedisConnection Connection, Task<bool> Task);

    public void Dispose()
    {
        _cancellationTokenSource?.Cancel();
        _cancellationTokenSource?.Dispose();
        _listenSocket?.Close();
        _listenSocket?.Dispose();
    }
}