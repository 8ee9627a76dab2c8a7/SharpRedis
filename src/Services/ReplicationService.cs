using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Transport;
using codecrafters_redis.src.EventBus;
using System.Net.Sockets;
using System.Text;

namespace codecrafters_redis.Services
{
    public class ReplicationService
    {
        private Socket? _masterSocket;
        private SocketTransport? _masterTransport;
        private RedisConnection? _masterConnection;
        private readonly ICommandContextFactory _contextFactory;
        private readonly ICommandQueue _commandQueue;
        private readonly SimpleEventBus _eventBus;

        public ReplicationService(SimpleEventBus eventBus, ICommandQueue commandQueue)
        {
            _eventBus = eventBus;
            _commandQueue = commandQueue;
            _contextFactory = new CommandContextFactory();
        }

        public async Task<bool> ConnectToMasterAsync(string masterHost, 
                                                    int masterPort, 
                                                    int localPort, 
                                                    CancellationToken cancellationToken)
        {
            try
            {
                Console.WriteLine($"Attempting to connect to master at {masterHost}:{masterPort}...");

                if (string.IsNullOrEmpty(masterHost))
                {
                    Console.WriteLine("Error: Master host is empty or null");
                    return false;
                }

                _masterSocket = new Socket(SocketType.Stream, ProtocolType.Tcp);
                var socketTransport = new SocketTransport(_masterSocket);
                _masterTransport = socketTransport;

                var connectTask = _masterSocket.ConnectAsync(masterHost, masterPort);
                var timeoutTask = Task.Delay(5000, cancellationToken);

                var completedTask = await Task.WhenAny(connectTask, timeoutTask);
                if (completedTask == timeoutTask)
                {
                    Console.WriteLine($"Connection to master timed out after 5 seconds");
                    return false;
                }

                await connectTask;

                Console.WriteLine($"Connected to master {masterHost}:{masterPort}");

                _masterTransport.Start();
                Console.WriteLine("[DEBUG] Master transport started");

                _masterConnection = new RedisConnection(socketTransport);
                Console.WriteLine("[DEBUG] Master connection created");

                string pingCommand = RespFormatter.FormatCommand("PING");
                Console.WriteLine($"[DEBUG] PING command formatted: '{pingCommand.Replace("\r\n", "\\r\\n")}'");

                byte[] pingBytes = Encoding.UTF8.GetBytes(pingCommand);
                await _masterTransport.SendWriter.WriteAsync(pingBytes);
                await _masterTransport.SendWriter.FlushAsync();
                Console.WriteLine("[DEBUG] PING sent and flushed");

                var pingResponse = await _masterConnection.ReadCommandAsync(cancellationToken);
                Console.WriteLine($"Master response to PING: {string.Join(" ", pingResponse ?? new List<string> { "NULL" })}");

                string replconfPortCmd = RespFormatter.FormatCommand("REPLCONF", "listening-port", localPort.ToString());
                byte[] replconfPortBytes = Encoding.UTF8.GetBytes(replconfPortCmd);
                await _masterTransport.SendWriter.WriteAsync(replconfPortBytes);
                await _masterTransport.SendWriter.FlushAsync();
                Console.WriteLine("[DEBUG] REPLCONF listening-port sent");

                var replconfPortResponse = await _masterConnection.ReadCommandAsync(cancellationToken);
                Console.WriteLine($"Master response to REPLCONF listening-port: {string.Join(" ", replconfPortResponse ?? new List<string> { "NULL" })}");

                string replconfCapaCmd = RespFormatter.FormatCommand("REPLCONF", "capa", "psync2");
                byte[] replconfCapaBytes = Encoding.UTF8.GetBytes(replconfCapaCmd);
                await _masterTransport.SendWriter.WriteAsync(replconfCapaBytes);
                await _masterTransport.SendWriter.FlushAsync();
                Console.WriteLine("[DEBUG] REPLCONF capa sent");

                var replconfCapaResponse = await _masterConnection.ReadCommandAsync(cancellationToken);
                Console.WriteLine($"Master response to REPLCONF capa: {string.Join(" ", replconfCapaResponse ?? new List<string> { "NULL" })}");

                string replconfPsyncCmd = RespFormatter.FormatCommand("PSYNC", "?", "-1");
                byte[] replconfPsyncBytes = Encoding.UTF8.GetBytes(replconfPsyncCmd);
                await _masterTransport.SendWriter.WriteAsync(replconfPsyncBytes);
                await _masterTransport.SendWriter.FlushAsync();
                Console.WriteLine("[DEBUG] PSYNC sent");

                var replconfPsyncResponse = await _masterConnection.ReadCommandAsync(cancellationToken);
                Console.WriteLine($"Master response to PSYNC: {string.Join(" ", replconfPsyncResponse ?? new List<string> { "NULL" })}");

                Console.WriteLine("[DEBUG] Reading RDB file with raw socket...");
                await ReceiveRdbFileAsync(_masterConnection);
                Console.WriteLine("[DEBUG] RDB file received and ignored");

                Console.WriteLine("[DEBUG] Redis connection ready for commands");

                _ = Task.Run(async () => await ListenToMasterAsync(cancellationToken), cancellationToken);

                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                Console.WriteLine("Connection to master was cancelled");
                return false;
            }
            catch (SocketException ex)
            {
                Console.WriteLine($"Failed to connect to master: {ex.Message}");
                Console.WriteLine($"Socket error code: {ex.SocketErrorCode}");

                if (ex.SocketErrorCode == SocketError.HostNotFound)
                {
                    Console.WriteLine($"Host '{masterHost}' could not be resolved. Please check the hostname.");
                    Console.WriteLine("If running locally, try using 'localhost' or '127.0.0.1' instead.");
                }

                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to start replica: {ex.Message}");
                return false;
            }
        }

        private async Task ReceiveRdbFileAsync(RedisConnection socket)
        {
            try
            {
                byte[] buffer = await socket.ReceiveRawDataAsync();
                string sizeHeader = Encoding.UTF8.GetString(buffer, 0, buffer.Length);

                Console.WriteLine($"[DEBUG] Total bytes received: {buffer.Length}");
                Console.WriteLine($"[DEBUG] Raw header: {sizeHeader.Replace("\r\n", "\\r\\n")}");

                int headerEndIndex = sizeHeader.IndexOf("\r\n");
                if (headerEndIndex == -1)
                {
                    Console.WriteLine("[ERROR] No \\r\\n found in header!");
                    return;
                }

                string sizeLine = sizeHeader.Substring(0, headerEndIndex);
                Console.WriteLine($"[DEBUG] Size line: '{sizeLine}'");

                if (sizeLine.StartsWith("$") && int.TryParse(sizeLine.Substring(1), out int rdbSize))
                {
                    Console.WriteLine($"[DEBUG] RDB size: {rdbSize} bytes");

                    int headerTotalLength = headerEndIndex + 2;
                    int rdbBytesAlreadyRead = buffer.Length - headerTotalLength;

                    Console.WriteLine($"[DEBUG] Header length: {headerTotalLength} bytes");
                    Console.WriteLine($"[DEBUG] RDB bytes already read: {rdbBytesAlreadyRead}/{rdbSize}");

                    if (rdbBytesAlreadyRead < 0)
                    {
                        Console.WriteLine("[ERROR] Negative RDB bytes - calculation error!");
                        rdbBytesAlreadyRead = 0;
                    }

                    if (rdbBytesAlreadyRead >= rdbSize)
                    {
                        Console.WriteLine("[DEBUG] All RDB bytes received in first packet");
                    }
                    else
                    {
                        while (rdbBytesAlreadyRead < rdbSize)
                        {
                            int remaining = rdbSize - rdbBytesAlreadyRead;
                            int toRead = Math.Min(remaining, buffer.Length);

                            Console.WriteLine($"[DEBUG] Need to read {remaining} more bytes...");
                            byte[] moreBytes = await socket.ReceiveRawDataAsync();

                            if (moreBytes.Length == 0)
                            {
                                Console.WriteLine("[ERROR] Socket closed while reading RDB!");
                                break;
                            }

                            rdbBytesAlreadyRead += moreBytes.Length;
                            Console.WriteLine($"[DEBUG] Read {moreBytes.Length} more bytes, total: {rdbBytesAlreadyRead}/{rdbSize}");
                        }
                    }

                    Console.WriteLine($"[DEBUG] RDB file completely received: {rdbSize} bytes");
                }
                else
                {
                    Console.WriteLine($"[ERROR] Invalid size line: '{sizeLine}'");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Error receiving RDB: {ex.Message}");
                Console.WriteLine($"[ERROR] Stack trace: {ex.StackTrace}");
                throw;
            }
        }

        private async Task ListenToMasterAsync(CancellationToken cancellationToken)
        {
            Console.WriteLine("[DEBUG] Starting to listen to master commands...");

            try
            {
                if (_masterConnection == null)
                {
                    Console.WriteLine("[ERROR] Master connection is null!");
                    return;
                }

                while (!cancellationToken.IsCancellationRequested && _masterConnection.IsConnected)
                {
                    var allCommands = await _masterConnection.ReadAllAvailableCommandsAsync();

                    if (allCommands == null || allCommands.Count == 0)
                    {
                        Console.WriteLine("[DEBUG] No commands received, master disconnected");
                        break;
                    }

                    foreach (var command in allCommands)
                    {
                        Console.WriteLine($"[DEBUG] Master sent command: {command[0]} with args: [{string.Join(", ", command.Skip(1))}]");

                        if (command[0].ToUpper() == "REPLCONF" && command.Count >= 3 &&
                            command[1].ToUpper() == "GETACK" && command[2] == "*")
                        {
                            Console.WriteLine("[DEBUG] Handling REPLCONF GETACK directly - bypassing queue");
                            await SendResponseDirectlyToMaster("*3\r\n$8\r\nREPLCONF\r\n$3\r\nACK\r\n$1\r\n0\r\n");
                        }
                        else
                        {
                            var commandWithContext = new CommandWithContext
                            {
                                Command = command,
                                Connection = _masterConnection,
                                IsFromClient = false
                            };
                            await _commandQueue.EnqueueBatchAsync(new[] { commandWithContext }, cancellationToken);
                            Console.WriteLine($"[DEBUG] Enqueued command {command[0]} to queue");
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Error in ListenToMasterAsync: {ex.Message}");
                Console.WriteLine($"[ERROR] Stack trace: {ex.StackTrace}");
            }

            Console.WriteLine("[DEBUG] Stopped listening to master");
        }

        private async Task SendResponseDirectlyToMaster(string response)
        {
            try
            {
                byte[] responseBytes = Encoding.UTF8.GetBytes(response);
                await _masterTransport.SendWriter.WriteAsync(responseBytes);
                await _masterTransport.SendWriter.FlushAsync();
                Console.WriteLine($"[DEBUG] Sent REPLCONF ACK response to master: {response.Replace("\r\n", "\\r\\n")}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Failed to send response to master: {ex.Message}");
            }
        }

    }
}