using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Transport;
using codecrafters_redis.src.EventBus;
using System.Net.Sockets;
using System.Text;
using codecrafters_redis.src.Replication;

namespace codecrafters_redis.Services
{
    public class ReplicationService : IDisposable
    {
        private Socket? _masterSocket;
        private SocketTransport? _masterTransport;
        private RedisConnection? _masterConnection;
        private readonly ICommandQueue _commandQueue;
        private readonly SimpleEventBus _eventBus;
        private readonly ReplicaState _replicaState;

        private volatile bool _disposed;
        private Task? _listenerTask;
        private CancellationTokenSource? _listenerCts = new CancellationTokenSource();

        public ReplicationService(
            SimpleEventBus eventBus, 
            ICommandQueue commandQueue,
            ReplicaState replicaState)
        {
            _eventBus = eventBus;
            _commandQueue = commandQueue;
            _replicaState = replicaState;
        }

        // à retravailler et renommer en handshake etc ..
        public async Task<bool> ConnectToMasterAsync(string masterHost, 
                                                    int masterPort, 
                                                    int localPort, 
                                                    CancellationToken cancellationToken)
        {
            try
            {

                if (string.IsNullOrEmpty(masterHost))
                {
                    return false;
                }

                _masterSocket = new Socket(SocketType.Stream, ProtocolType.Tcp);
                var socketTransport = new SocketTransport(_masterSocket);
                _masterTransport = socketTransport;

                using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(5));

                await _masterSocket.ConnectAsync(masterHost, masterPort, timeoutCts.Token);

                _masterTransport.Start();

                _masterConnection = new RedisConnection(socketTransport);

                string pingCommand = RespFormatter.FormatCommand("PING");

                byte[] pingBytes = Encoding.UTF8.GetBytes(pingCommand);
                await _masterTransport.SendWriter.WriteAsync(pingBytes);
                await _masterTransport.SendWriter.FlushAsync();

                var pingResponse = await _masterConnection.ReadCommandAsync(cancellationToken);

                string replconfPortCmd = RespFormatter.FormatCommand("REPLCONF", "listening-port", localPort.ToString());
                byte[] replconfPortBytes = Encoding.UTF8.GetBytes(replconfPortCmd);
                await _masterTransport.SendWriter.WriteAsync(replconfPortBytes);
                await _masterTransport.SendWriter.FlushAsync();

                var replconfPortResponse = await _masterConnection.ReadCommandAsync(cancellationToken);

                string replconfCapaCmd = RespFormatter.FormatCommand("REPLCONF", "capa", "psync2");
                byte[] replconfCapaBytes = Encoding.UTF8.GetBytes(replconfCapaCmd);
                await _masterTransport.SendWriter.WriteAsync(replconfCapaBytes);
                await _masterTransport.SendWriter.FlushAsync();

                var replconfCapaResponse = await _masterConnection.ReadCommandAsync(cancellationToken);

                string replconfPsyncCmd = RespFormatter.FormatCommand("PSYNC", "?", "-1");
                byte[] replconfPsyncBytes = Encoding.UTF8.GetBytes(replconfPsyncCmd);
                await _masterTransport.SendWriter.WriteAsync(replconfPsyncBytes);
                await _masterTransport.SendWriter.FlushAsync();

                var replconfPsyncResponse = await _masterConnection.ReadCommandAsync(cancellationToken);

                await ReceiveRdbFileAsync(_masterConnection);

                _listenerTask = Task.Run(async () => await ListenToMasterAsync(_listenerCts.Token));

                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                return false;
            }
            catch (SocketException ex)
            {
                if (ex.SocketErrorCode == SocketError.HostNotFound)
                {
                }

                return false;
            }
            catch (Exception ex)
            {
                return false;
            }
        }

        private async Task ReceiveRdbFileAsync(RedisConnection socket)
        {
            try
            {
                byte[] rdbData = await socket.ReceiveRdbFileAsync();
            }
            catch (Exception ex)
            {
                throw;
            }
        }

        private async Task ListenToMasterAsync(CancellationToken cancellationToken)
        {

            try
            {
                if (_masterConnection == null)
                {
                    return;
                }

                while (!cancellationToken.IsCancellationRequested && _masterConnection.IsConnected)
                {
                    var commandsWithSize = await _masterConnection.ReadAllAvailableCommandsWithSizeAsync();

                    if (commandsWithSize == null || commandsWithSize.Count == 0)
                    {
                        break;
                    }

                    foreach (var command in commandsWithSize)
                    {
                        
                        if (command.Command[0].ToUpper() == "REPLCONF" && 
                            command.Command.Count >= 3 &&
                            command.Command[1].ToUpper() == "GETACK" && 
                            command.Command[2] == "*")
                        {
                            long currentOffset = _replicaState.GetOffset();

                            string response = FormatReplConfAck(currentOffset);
                            await SendResponseDirectlyToMaster(response);
                            _replicaState.IncrementOffset(command.ByteSize);
                        }
                        else
                        {
                            var cmd = new CommandQueueItem(command.Command, _masterConnection, false);

                            await _commandQueue.EnqueueBatchAsync(new[] { cmd }, cancellationToken);

                            _replicaState.IncrementOffset(command.ByteSize);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
            }

        }

        private string FormatReplConfAck(long offset)
        {
            string offsetStr = offset.ToString();
            return $"*3\r\n$8\r\nREPLCONF\r\n$3\r\nACK\r\n${offsetStr.Length}\r\n{offsetStr}\r\n";
        }

        private async Task SendResponseDirectlyToMaster(string response)
        {
            try
            {
                byte[] responseBytes = Encoding.UTF8.GetBytes(response);
                await _masterTransport.SendWriter.WriteAsync(responseBytes);
                await _masterTransport.SendWriter.FlushAsync();
            }
            catch (Exception ex)
            {
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;

            _listenerCts?.Cancel();

            _listenerTask?.Wait(1000);

            _listenerCts?.Dispose();

            if (_masterTransport != null)
            {
                _masterTransport.Dispose();
            }

            if (_masterConnection != null)
            {
                _masterConnection.Dispose();
            }

            if( _masterSocket != null)
            {
                _masterSocket.Dispose();
            }
        }
    }
}