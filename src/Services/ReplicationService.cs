using codecrafters_redis.src.Commands;
using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Services;
using System.Net.Sockets;
    using System.Text;

    namespace codecrafters_redis.Services
    {
        public class ReplicationService
        {
            private Socket? _masterSocket;
            private RedisConnection? _masterConnection;

            public async Task<bool> ConnectToMasterAsync(string masterHost, int masterPort, int localPort)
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

                    var connectTask = _masterSocket.ConnectAsync(masterHost, masterPort);
                    var timeoutTask = Task.Delay(5000); // 5 second timeout

                    var completedTask = await Task.WhenAny(connectTask, timeoutTask);
                    if (completedTask == timeoutTask)
                    {
                        Console.WriteLine($"Connection to master timed out after 5 seconds");
                        return false;
                    }

                    await connectTask;

                    Console.WriteLine($"Connected to master {masterHost}:{masterPort}");

                    string pingCommand = RespFormatter.FormatCommand("PING");
                    await SendResponseAsync(pingCommand, _masterSocket);

                    string pingResponse = await ReceiveResponseAsync(_masterSocket);
                    Console.WriteLine($"Master response to PING: {pingResponse}");

                    string replconfPortCmd = RespFormatter.FormatCommand("REPLCONF", "listening-port", localPort.ToString());
                    await SendResponseAsync(replconfPortCmd, _masterSocket);

                    string replconfPortResponse = await ReceiveResponseAsync(_masterSocket);
                    Console.WriteLine($"Master response to REPLCONF listening-port: {replconfPortResponse}");

                    string replconfCapaCmd = RespFormatter.FormatCommand("REPLCONF", "capa", "psync2");
                    await SendResponseAsync(replconfCapaCmd, _masterSocket);

                    string replconfCapaResponse = await ReceiveResponseAsync(_masterSocket);

                    string replconfPsyncCmd = RespFormatter.FormatCommand("PSYNC", "?", "-1");
                    await SendResponseAsync(replconfPsyncCmd, _masterSocket);

                    string replconfPsyncResponse = await ReceiveResponseAsync(_masterSocket);
                    Console.WriteLine($"Master response to REPLCONF psync: {replconfPsyncResponse}");

                    Console.WriteLine("[DEBUG] Reading RDB file with raw socket...");
                    await ReceiveRdbFileAsync(_masterSocket);
                    Console.WriteLine("[DEBUG] RDB file received and ignored");

                  
                    Console.WriteLine("[DEBUG] Creating Redis connection for commands...");
                    _masterConnection = new RedisConnection(_masterSocket);
                    _masterConnection.Start();
                    Console.WriteLine("[DEBUG] Redis connection started");

                    _ = Task.Run(async () => await ListenToMasterAsync());

                    return true;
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

        private async Task ReceiveRdbFileAsync(Socket socket)
        {
            try
            {
                byte[] buffer = new byte[1024];
                int bytesRead = await socket.ReceiveAsync(buffer, SocketFlags.None);
                string sizeHeader = Encoding.UTF8.GetString(buffer, 0, bytesRead);

                Console.WriteLine($"[DEBUG] Total bytes received: {bytesRead}");
                Console.WriteLine($"[DEBUG] Raw header: {sizeHeader.Replace("\r\n", "\\r\\n")}");

                // 🔧 Trouver où se termine l'en-tête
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

                    // 🔧 Calcul correct de l'en-tête
                    int headerTotalLength = headerEndIndex + 2; // Position après \r\n
                    int rdbBytesAlreadyRead = bytesRead - headerTotalLength;

                    Console.WriteLine($"[DEBUG] Header length: {headerTotalLength} bytes");
                    Console.WriteLine($"[DEBUG] RDB bytes already read: {rdbBytesAlreadyRead}/{rdbSize}");

                    // Vérification de sécurité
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
                        // Lire le reste
                        while (rdbBytesAlreadyRead < rdbSize)
                        {
                            int remaining = rdbSize - rdbBytesAlreadyRead;
                            int toRead = Math.Min(remaining, buffer.Length);

                            Console.WriteLine($"[DEBUG] Need to read {remaining} more bytes...");
                            int moreBytes = await socket.ReceiveAsync(new ArraySegment<byte>(buffer, 0, toRead), SocketFlags.None);

                            if (moreBytes == 0)
                            {
                                Console.WriteLine("[ERROR] Socket closed while reading RDB!");
                                break;
                            }

                            rdbBytesAlreadyRead += moreBytes;
                            Console.WriteLine($"[DEBUG] Read {moreBytes} more bytes, total: {rdbBytesAlreadyRead}/{rdbSize}");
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

        private async Task ListenToMasterAsync()
            {
                Console.WriteLine("[DEBUG] Starting to listen to master commands...");

                try
                {
                    if (_masterConnection == null)
                    {
                        Console.WriteLine("[ERROR] Master connection is null!");
                        return;
                    }

                    while (_masterConnection.IsConnected)
                    {
                        var command = await _masterConnection.ReadCommandAsync();

                        if (command == null || command.Count == 0)
                        {
                            Console.WriteLine("[DEBUG] No command received, master disconnected");
                            break;
                        }

                        Console.WriteLine($"[DEBUG] Received command from master: {string.Join(" ", command)}");

                        var context = CommandContext.FromReplica(_masterSocket);
                        var processor = new CommandProcessor(true);
                        await processor.ProcessCommandAsync(command, context);

                        Console.WriteLine($"[DEBUG] Processed command from master: {string.Join(" ", command)}");
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[ERROR] Error in ListenToMasterAsync: {ex.Message}");
                    Console.WriteLine($"[ERROR] Stack trace: {ex.StackTrace}");
                }

                Console.WriteLine("[DEBUG] Stopped listening to master");
            }

            private async Task SendResponseAsync(string response, Socket socket)
            {
                byte[] responseBytes = Encoding.UTF8.GetBytes(response);
                await socket.SendAsync(new ArraySegment<byte>(responseBytes), SocketFlags.None);
            }

            private async Task<string> ReceiveResponseAsync(Socket socket)
            {
                byte[] buffer = new byte[1024];
                int bytesReceived = await socket.ReceiveAsync(buffer, SocketFlags.None);
                return Encoding.UTF8.GetString(buffer, 0, bytesReceived);
            }

        }
    }