using codecrafters_redis.Services;
using codecrafters_redis.src.Models;
using codecrafters_redis.src.ReplicationManager;

using codecrafters_redis.src.Services;
using codecrafters_redis.src.Services.factories;
using codecrafters_redis.src.Transport;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using System.Net;
using System.Net.Sockets;
using System.Threading.Channels;

namespace codecrafters_redis.src.Server;

public class RedisServer : IHostedService
{
    private readonly RedisConfiguration _config;
    private readonly ReplicationService _replicationService;
    private readonly IReplicationManager _replicationManager;
    private readonly ClientHandlerFactory _clientHandlerFactory;
    private readonly ILogger<RedisServer> _logger;

    private Socket? _listenSocket;
    private readonly Channel<ConnectionTask> _connectionHandlerChannel;
    private CancellationTokenSource? _cts;
    private Task? _listeningTask;
    private Task? _handlingTask;
    private Task? _replicaTask;

    public RedisServer(
        RedisConfiguration config,
        ReplicationService replicationService,
        IReplicationManager replicationManager,
        ClientHandlerFactory clientHandlerFactory,
        ILogger<RedisServer> logger)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _replicationService = replicationService ?? throw new ArgumentNullException(nameof(replicationService));
        _replicationManager = replicationManager ?? throw new ArgumentNullException(nameof(replicationManager));
        _clientHandlerFactory = clientHandlerFactory ?? throw new ArgumentNullException(nameof(clientHandlerFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));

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

    private async Task StartReplicaConnectionAsync(CancellationToken cancellationToken)
    {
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
                return;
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
                    return;
                }

                await Task.Delay(retryDelayMs, cancellationToken);
            }
        }
    }

    private void StartServerListening(CancellationToken cancellationToken)
    {

        InitializeListenSocket();

        _listeningTask = StartListening(cancellationToken);
        _handlingTask = HandleConnections(cancellationToken);

        _logger.LogInformation("Server listening on port {Port}", _config.LocalPort);
    }
    private void InitializeListenSocket()
    {
        try
        {
            _listenSocket = new Socket(AddressFamily.InterNetworkV6, SocketType.Stream, ProtocolType.Tcp);
            _listenSocket.SetSocketOption(SocketOptionLevel.IPv6, SocketOptionName.IPv6Only, false);
            if (!OperatingSystem.IsWindows()){
                
                _listenSocket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            }
           

            var endpoint = new IPEndPoint(IPAddress.IPv6Any, _config.LocalPort);

            _listenSocket.Bind(endpoint);
            _listenSocket.Listen(128);

            _logger.LogDebug("Server socket bound to {Endpoint} (dual-stack, IPv4+IPv6)", _listenSocket.LocalEndPoint);
        }
        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.AddressFamilyNotSupported)
        {
            _logger.LogWarning("IPv6 not supported, falling back to IPv4 only");

            _listenSocket?.Dispose();
            _listenSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
            if (!OperatingSystem.IsWindows())
            {
                _listenSocket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            }

            var endpoint = new IPEndPoint(IPAddress.Any, _config.LocalPort);
            _listenSocket.Bind(endpoint);
            _listenSocket.Listen(128);

            _logger.LogDebug("Server socket bound to {Endpoint} (IPv4 only)", _listenSocket.LocalEndPoint);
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
                _logger.LogInformation("Processing ConnectionTask for {ConnectionId} - IsCompleted={IsCompleted}, IsReplica={IsReplica}",
                           connectionTask.Connection.ConnectionId,
                           connectionTask.Task.IsCompleted,
                           connectionTask.Connection.IsReplica);

                if (connectionTask.Task.IsCompleted)
                {
                    await ProcessCompletedConnection(connectionTask, cancellationToken);
                }
                else if (connectionTask.Task.IsFaulted || connectionTask.Task.IsCanceled)
                {
                    _logger.LogWarning("ConnectionTask failed or cancelled for {ConnectionId}: {Error}",
                        connectionTask.Connection.ConnectionId,
                        connectionTask.Task.Exception?.GetBaseException()?.Message ?? "Unknown error");

                    if (!connectionTask.Connection.IsReplica &&
                        !_replicationManager.IsReplicaAlreadyRegistered(connectionTask.Connection.ConnectionId))                    {
                        connectionTask.Connection.Dispose();
                    }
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

            // Pour les clients normaux qui veulent continuer
            if (shouldContinue && connectionTask.Connection.IsConnected)
            {
                // Re-check si c'est devenu un replica entre temps
                if (connectionTask.Connection.IsReplica ||
                    _replicationManager.IsReplicaAlreadyRegistered(connectionTask.Connection.ConnectionId))
                {
                    _logger.LogInformation("Replica connection {ConnectionId} - Not re-queuing (managed by ReplicationManager)",
                        connectionTask.Connection.ConnectionId);
                    return;
                }

                var clientHandler = _clientHandlerFactory.CreateClientHandler();
                var newTask = clientHandler.ProcessSingleCommandAsync(connectionTask.Connection, cancellationToken);
                var newConnectionTask = new ConnectionTask(connectionTask.Connection, newTask);

                await _connectionHandlerChannel.Writer.WriteAsync(newConnectionTask, cancellationToken);

                _logger.LogDebug("Re-queued connection {ConnectionId} for next command",
                    connectionTask.Connection.ConnectionId);
            }
            else
            {
                // Connection terminée, mais vérifier si c'est un replica
                if (connectionTask.Connection.IsReplica ||
                    _replicationManager.IsReplicaAlreadyRegistered(connectionTask.Connection.ConnectionId))
                {
                    _logger.LogInformation("Replica connection {ConnectionId} - Not disposing (managed by ReplicationManager)",
                        connectionTask.Connection.ConnectionId);
                    return;
                }

                _logger.LogDebug("Connection {ConnectionId} ended gracefully, disposing",
                    connectionTask.Connection.ConnectionId);
                connectionTask.Connection.Dispose();
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing completed connection {ConnectionId}",
                connectionTask.Connection.ConnectionId);

            // Ne disposer que si ce n'est pas un replica
            if (!connectionTask.Connection.IsReplica &&
                !_replicationManager.IsReplicaAlreadyRegistered(connectionTask.Connection.ConnectionId))
            {
                connectionTask.Connection.Dispose();
            }
        }
    }

    private async Task HandlePendingConnection(ConnectionTask connectionTask, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(50, cancellationToken);
            await _connectionHandlerChannel.Writer.WriteAsync(connectionTask, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logger.LogDebug("Pending connection {ConnectionId} dropped during shutdown",
                connectionTask.Connection.ConnectionId);
            connectionTask.Connection.Dispose();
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

    private record ConnectionTask(RedisConnection Connection, Task<bool> Task);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        try
        {
            _logger.LogInformation("Starting server listening on port {Port}", _config.LocalPort);
            StartServerListening(_cts.Token);

            if (_config.IsReplica)
            {
                _logger.LogInformation("Starting replica connection to {MasterHost}:{MasterPort}",
                    _config.MasterHost, _config.MasterPort);

                _replicaTask = StartReplicaConnectionAsync(_cts.Token);
            }
            else
            {
                _logger.LogInformation("Running as Master on port {Port}", _config.LocalPort);
            }

            return Task.CompletedTask;
        }
        catch (Exception ex)
        {
            _logger.LogCritical(ex, "Failed to start RedisServer");
            throw;
        }
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        _logger.LogInformation("Stopping RedisServer...");

        try
        {
            _cts?.Cancel();

            _listenSocket?.Close();
            _listenSocket?.Dispose();

            if (_listeningTask != null)
            {
                await _listeningTask.WaitAsync(cancellationToken);
            }

            _connectionHandlerChannel.Writer.TryComplete();

            var remaining = new[] { _handlingTask, _replicaTask }.OfType<Task>();
            await Task.WhenAll(remaining).WaitAsync(cancellationToken);

            _logger.LogInformation("RedisServer stopped");
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("RedisServer shutdown did not complete before the host timeout");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during RedisServer shutdown");
        }
        finally
        {
            _cts?.Dispose();
        }
    }
}