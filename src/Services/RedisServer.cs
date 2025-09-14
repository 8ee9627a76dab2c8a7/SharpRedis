using codecrafters_redis.src.EventBus;
using codecrafters_redis.src.Models;
using codecrafters_redis.src.ReplicationManager;
using codecrafters_redis.src.Services;
using codecrafters_redis.src.Services.factories;
using codecrafters_redis.src.Services.Factories;
using codecrafters_redis.src.Transport;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;

namespace codecrafters_redis.Services;

public class RedisServer : IDisposable
{
    private readonly RedisConfiguration _config;
    private readonly ReplicationService _replicationService;
    private readonly ReplicationManager _replicationManager;
    private readonly CommandBatchProcessor _batchProcessor;
    private readonly ClientHandlerFactory _clientHandlerFactory;
    private readonly ILogger<RedisServer> _logger;

    private Socket? _listenSocket;
    private readonly Channel<ConnectionTask> _connectionHandlerChannel;
    private readonly CancellationTokenSource _cancellationTokenSource;
    private readonly List<Task> _backgroundTasks;

    // ✅ AMÉLIORATION: Constructeur avec DI pure
    public RedisServer(
        RedisConfiguration config,
        ReplicationService replicationService,
        ReplicationManager replicationManager,
        CommandBatchProcessor batchProcessor,
        ClientHandlerFactory clientHandlerFactory,
        ILogger<RedisServer> logger)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _replicationService = replicationService ?? throw new ArgumentNullException(nameof(replicationService));
        _replicationManager = replicationManager ?? throw new ArgumentNullException(nameof(replicationManager));
        _batchProcessor = batchProcessor ?? throw new ArgumentNullException(nameof(batchProcessor));
        _clientHandlerFactory = clientHandlerFactory ?? throw new ArgumentNullException(nameof(clientHandlerFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

        _cancellationTokenSource = new CancellationTokenSource();
        _backgroundTasks = new List<Task>();

        _connectionHandlerChannel = Channel.CreateBounded<ConnectionTask>(
            new BoundedChannelOptions(1000)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = true
            });

        _logger.LogInformation("RedisServer initialized - IsReplica: {IsReplica}, Port: {Port}",
            _config.IsReplica, _config.LocalPort);
    }

    public async Task Start()
    {
        var cancellationToken = _cancellationTokenSource.Token;

        try
        {
            _batchProcessor.Start();

            if (_config.IsReplica)
            {
                _logger.LogInformation("Starting as Replica of {MasterHost}:{MasterPort}",
                    _config.MasterHost, _config.MasterPort);
                await StartReplicaConnectionAsync(cancellationToken);

                _logger.LogInformation("Replica connected to master, now listening on port {Port}",
                    _config.LocalPort);
                await StartServerListeningAsync(cancellationToken);
            }
            else
            {
                _logger.LogInformation("Starting as Master on port {Port}", _config.LocalPort);
                await StartServerListeningAsync(cancellationToken);
            }
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Failed to start RedisServer");
            throw;
        }
    }

    private async Task StartReplicaConnectionAsync(CancellationToken cancellationToken)
    {
        try
        {
            _logger.LogDebug("Connecting to master at {MasterHost}:{MasterPort}",
                _config.MasterHost, _config.MasterPort);

            await _replicationService.ConnectToMasterAsync(
                _config.MasterHost!,
                _config.MasterPort!.Value,
                _config.LocalPort,
                cancellationToken);

            _logger.LogInformation("Successfully connected to master");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to connect to master");
            throw;
        }
    }

    private async Task StartServerListeningAsync(CancellationToken cancellationToken)
    {
        InitializeListenSocket();

        var listeningTask = StartListening(cancellationToken);
        var handlingTask = HandleConnections(cancellationToken);

        _backgroundTasks.Add(listeningTask);
        _backgroundTasks.Add(handlingTask);

        _logger.LogInformation("Server listening on port {Port}", _config.LocalPort);

        await Task.WhenAll(_backgroundTasks);
    }

    private void InitializeListenSocket()
    {
        try
        {
            _listenSocket = new Socket(SocketType.Stream, ProtocolType.Tcp);
            _listenSocket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            _listenSocket.Bind(new IPEndPoint(IPAddress.Any, _config.LocalPort));
            _listenSocket.Listen(128);

            _logger.LogDebug("Server socket bound to port {Port}", _config.LocalPort);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize listen socket on port {Port}", _config.LocalPort);
            throw;
        }
    }

    private async Task HandleConnections(CancellationToken cancellationToken)
    {
        _logger.LogDebug("HandleConnections consumer started");

        try
        {
            await foreach (var connectionTask in _connectionHandlerChannel.Reader.ReadAllAsync(cancellationToken))
            {
                _logger.LogDebug("Processing ConnectionTask for {ConnectionId}",
                    connectionTask.Connection.ConnectionId);

                if (connectionTask.Task.IsCompleted)
                {
                    await ProcessCompletedConnection(connectionTask, cancellationToken);
                }
                else if (connectionTask.Task.IsFaulted || connectionTask.Task.IsCanceled)
                {
                    _logger.LogWarning("ConnectionTask failed or cancelled for {ConnectionId}",
                        connectionTask.Connection.ConnectionId);
                    connectionTask.Connection.Dispose();
                }
                else
                {
                    // ✅ AMÉLIORATION: Gestion plus robuste des tâches en cours
                    await HandlePendingConnection(connectionTask, cancellationToken);
                }
            }
        }
        catch (OperationCanceledException)
        {
            _logger.LogInformation("HandleConnections cancelled");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "HandleConnections fatal error");
        }
    }

    private async Task ProcessCompletedConnection(ConnectionTask connectionTask, CancellationToken cancellationToken)
    {
        try
        {
            var shouldContinue = await connectionTask.Task;

            if (shouldContinue && connectionTask.Connection.IsConnected)
            {
                // ✅ AMÉLIORATION: Utilise la factory au lieu de créer manuellement
                var clientHandler = _clientHandlerFactory.CreateClientHandler();
                var newTask = clientHandler.ProcessSingleCommandAsync(connectionTask.Connection, cancellationToken);
                var newConnectionTask = new ConnectionTask(connectionTask.Connection, newTask);

                await _connectionHandlerChannel.Writer.WriteAsync(newConnectionTask, cancellationToken);

                _logger.LogDebug("Re-queued connection {ConnectionId} for next command",
                    connectionTask.Connection.ConnectionId);
            }
            else
            {
                _logger.LogDebug("Connection {ConnectionId} ended",
                    connectionTask.Connection.ConnectionId);
                connectionTask.Connection.Dispose();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing completed connection {ConnectionId}",
                connectionTask.Connection.ConnectionId);
            connectionTask.Connection.Dispose();
        }
    }

    private async Task HandlePendingConnection(ConnectionTask connectionTask, CancellationToken cancellationToken)
    {
        try
        {
            // Attendre un court délai avant de re-vérifier
            await Task.Delay(50, cancellationToken);
            await _connectionHandlerChannel.Writer.WriteAsync(connectionTask, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling pending connection {ConnectionId}",
                connectionTask.Connection.ConnectionId);
            connectionTask.Connection.Dispose();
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
                _logger.LogDebug("Waiting for client connection...");
                var client = await _listenSocket.AcceptAsync(cancellationToken);

                _logger.LogDebug("New connection: {RemoteEndPoint} → {LocalEndPoint}",
                    client.RemoteEndPoint, client.LocalEndPoint);

                // ✅ AMÉLIORATION: Gestion d'erreur pour chaque nouvelle connexion
                await HandleNewConnection(client, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogInformation("StartListening cancelled");
        }
        catch (ObjectDisposedException)
        {
            _logger.LogInformation("StartListening stopped - socket disposed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "StartListening fatal error");
        }
    }

    private async Task HandleNewConnection(Socket client, CancellationToken cancellationToken)
    {
        try
        {
            var transport = new SocketTransport(client);
            transport.Start();

            var connection = new RedisConnection(transport);

            // ✅ AMÉLIORATION: Utilise la factory
            var clientHandler = _clientHandlerFactory.CreateClientHandler();
            var handlerTask = clientHandler.ProcessSingleCommandAsync(connection, cancellationToken);
            var connectionTask = new ConnectionTask(connection, handlerTask);

            await _connectionHandlerChannel.Writer.WriteAsync(connectionTask, cancellationToken);

            _logger.LogDebug("Queued new connection {ConnectionId}", connection.ConnectionId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling new connection from {RemoteEndPoint}",
                client.RemoteEndPoint);
            client.Dispose();
        }
    }

    // Méthodes obsolètes conservées pour compatibilité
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
        _logger.LogInformation("Disposing RedisServer...");

        try
        {
            _cancellationTokenSource?.Cancel();

            // Arrêter le batch processor
            _batchProcessor?.Dispose();

            // Fermer le socket d'écoute
            _listenSocket?.Close();
            _listenSocket?.Dispose();

            // Attendre que les tâches se terminent
            if (_backgroundTasks.Any())
            {
                Task.WaitAll(_backgroundTasks.ToArray(), TimeSpan.FromSeconds(5));
            }

            _cancellationTokenSource?.Dispose();

            _logger.LogInformation("RedisServer disposed");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during RedisServer disposal");
        }
    }
}