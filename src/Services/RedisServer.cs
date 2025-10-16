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
            // ✅ FIX: Démarrer le batch processor en premier
            _batchProcessor.Start();

            // ✅ FIX: Démarrer l'écoute en premier pour tous les serveurs
            _logger.LogInformation("Starting server listening on port {Port}", _config.LocalPort);
            await StartServerListeningAsync(cancellationToken);

            // ✅ FIX: Si c'est un replica, se connecter au master en parallèle
            if (_config.IsReplica)
            {
                _logger.LogInformation("Starting replica connection to {MasterHost}:{MasterPort}",
                    _config.MasterHost, _config.MasterPort);

                // Démarrer la connexion au master en arrière-plan
                var replicaConnectionTask = StartReplicaConnectionAsync(cancellationToken);
                _backgroundTasks.Add(replicaConnectionTask);
            }
            else
            {
                _logger.LogInformation("Running as Master on port {Port}", _config.LocalPort);
            }

            // Attendre que toutes les tâches soient terminées
            await Task.WhenAll(_backgroundTasks);
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Failed to start RedisServer");
            throw;
        }
    }

    private async Task StartReplicaConnectionAsync(CancellationToken cancellationToken)
    {
        // ✅ FIX: Retry logic pour la connexion au master
        int retryCount = 0;
        const int maxRetries = 5;
        const int retryDelayMs = 2000;

        while (retryCount < maxRetries && !cancellationToken.IsCancellationRequested)
        {
            try
            {
                _logger.LogDebug("Attempting to connect to master at {MasterHost}:{MasterPort} (attempt {Attempt}/{MaxAttempts})",
                    _config.MasterHost, _config.MasterPort, retryCount + 1, maxRetries);

                await _replicationService.ConnectToMasterAsync(
                    _config.MasterHost!,
                    _config.MasterPort!.Value,
                    _config.LocalPort,
                    cancellationToken);

                _logger.LogInformation("Successfully connected to master");
                return; // Connexion réussie
            }
            catch (Exception ex)
            {
                retryCount++;
                _logger.LogWarning(ex, "Failed to connect to master (attempt {Attempt}/{MaxAttempts}): {Error}",
                    retryCount, maxRetries, ex.Message);

                if (retryCount >= maxRetries)
                {
                    _logger.LogError("Failed to connect to master after {MaxRetries} attempts. Continuing as standalone server.",
                        maxRetries);
                    return; // Continue en mode standalone
                }

                // Attendre avant de retry
                await Task.Delay(retryDelayMs, cancellationToken);
            }
        }
    }

    private async Task StartServerListeningAsync(CancellationToken cancellationToken)
    {
        if (!IsPortAvailable(_config.LocalPort))
        {
            throw new InvalidOperationException($"Port {_config.LocalPort} is already in use");
        }

        InitializeListenSocket();

        var listeningTask = StartListening(cancellationToken);
        var handlingTask = HandleConnections(cancellationToken);

        _backgroundTasks.Add(listeningTask);
        _backgroundTasks.Add(handlingTask);

        _logger.LogInformation("Server listening on port {Port}", _config.LocalPort);
    }

    // ✅ FIX: Méthode pour vérifier la disponibilité du port
    private bool IsPortAvailable(int port)
    {
        try
        {
            using var listener = new TcpListener(IPAddress.Any, port);
            listener.Start();
            listener.Stop();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private void InitializeListenSocket()
    {
        try
        {
            _listenSocket = new Socket(AddressFamily.InterNetworkV6, SocketType.Stream, ProtocolType.Tcp);

            _listenSocket.SetSocketOption(SocketOptionLevel.IPv6, SocketOptionName.IPv6Only, false);
            _listenSocket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);

            var endpoint = new IPEndPoint(IPAddress.IPv6Any, _config.LocalPort);

            Console.WriteLine($"[DEBUG] Attempting to bind dual-stack to: {endpoint}");
            Console.WriteLine($"[DEBUG] Config LocalPort: {_config.LocalPort}");

            _listenSocket.Bind(endpoint);

            var actualEndpoint = _listenSocket.LocalEndPoint;
            Console.WriteLine($"[DEBUG] Successfully bound to: {actualEndpoint}");
            Console.WriteLine($"[DEBUG] Socket will accept both IPv4 and IPv6 connections");

            _listenSocket.Listen(128);

            _logger.LogDebug("Server socket bound to {Endpoint} (dual-stack)", actualEndpoint);
        }
        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.AddressFamilyNotSupported)
        {
            Console.WriteLine("[WARNING] IPv6 not supported, falling back to IPv4 only");

            _listenSocket?.Dispose();
            _listenSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            _listenSocket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);

            var endpoint = new IPEndPoint(IPAddress.Any, _config.LocalPort);
            Console.WriteLine($"[DEBUG] Fallback binding to IPv4: {endpoint}");

            _listenSocket.Bind(endpoint);
            _listenSocket.Listen(128);

            Console.WriteLine($"[DEBUG] Successfully bound to IPv4: {_listenSocket.LocalEndPoint}");
            _logger.LogDebug("Server socket bound to {Endpoint} (IPv4 only)", _listenSocket.LocalEndPoint);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] Failed to bind to port {_config.LocalPort}: {ex.Message}");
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
                    _logger.LogWarning("ConnectionTask failed or cancelled for {ConnectionId}: {Error}",
                        connectionTask.Connection.ConnectionId,
                        connectionTask.Task.Exception?.GetBaseException()?.Message ?? "Unknown error");
                    connectionTask.Connection.Dispose();
                }
                else
                {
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
                var clientHandler = _clientHandlerFactory.CreateClientHandler();
                var newTask = clientHandler.ProcessSingleCommandAsync(connectionTask.Connection, cancellationToken);
                var newConnectionTask = new ConnectionTask(connectionTask.Connection, newTask);

                await _connectionHandlerChannel.Writer.WriteAsync(newConnectionTask, cancellationToken);

                _logger.LogDebug("Re-queued connection {ConnectionId} for next command",
                    connectionTask.Connection.ConnectionId);
            }
            else
            {
                _logger.LogDebug("Connection {ConnectionId} ended gracefully",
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
                _logger.LogDebug("Waiting for client connection on port {Port}...", _config.LocalPort);

                try
                {
                    var client = await _listenSocket.AcceptAsync(cancellationToken);

                    _logger.LogDebug("New connection: {RemoteEndPoint} → {LocalEndPoint}",
                        client.RemoteEndPoint, client.LocalEndPoint);

                    // ✅ FIX: Ne pas attendre la création des connexions pour éviter de bloquer l'accept
                    _ = Task.Run(async () => await HandleNewConnection(client, cancellationToken), cancellationToken);
                }
                catch (SocketException ex) when (ex.SocketErrorCode == SocketError.Interrupted ||
                                                 ex.SocketErrorCode == SocketError.OperationAborted)
                {
                    _logger.LogDebug("Socket accept interrupted");
                    break;
                }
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

            var clientHandler = _clientHandlerFactory.CreateClientHandler();
            var handlerTask = clientHandler.ProcessSingleCommandAsync(connection, cancellationToken);
            var connectionTask = new ConnectionTask(connection, handlerTask);

            await _connectionHandlerChannel.Writer.WriteAsync(connectionTask, cancellationToken);

            _logger.LogDebug("Queued new connection {ConnectionId} from {RemoteEndPoint}",
                connection.ConnectionId, client.RemoteEndPoint);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error handling new connection from {RemoteEndPoint}",
                client.RemoteEndPoint);

            try
            {
                client.Dispose();
            }
            catch (Exception disposeEx)
            {
                _logger.LogWarning(disposeEx, "Error disposing failed connection");
            }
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
            // ✅ FIX: Fermer le channel en premier
            _connectionHandlerChannel.Writer.Complete();

            _cancellationTokenSource?.Cancel();

            // Arrêter le batch processor
            _batchProcessor?.Dispose();

            // Fermer le socket d'écoute
            try
            {
                _listenSocket?.Shutdown(SocketShutdown.Both);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Error shutting down listen socket");
            }

            _listenSocket?.Close();
            _listenSocket?.Dispose();

            // Attendre que les tâches se terminent avec timeout plus long
            if (_backgroundTasks.Any())
            {
                var completedTasks = Task.WaitAll(_backgroundTasks.ToArray(), TimeSpan.FromSeconds(10));
                if (!completedTasks)
                {
                    _logger.LogWarning("Some background tasks did not complete within timeout");
                }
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