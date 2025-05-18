using System.Net.Sockets;
using System.Text;

namespace codecrafters_redis.Services
{
    public class ReplicationService
    {
        public async Task<bool> ConnectToMasterAsync(string masterHost, int masterPort)
        {
            try
            {
                Console.WriteLine($"Attempting to connect to master at {masterHost}:{masterPort}...");

                // Validate host
                if (string.IsNullOrEmpty(masterHost))
                {
                    Console.WriteLine("Error: Master host is empty or null");
                    return false;
                }

                Socket masterSocket = new Socket(SocketType.Stream, ProtocolType.Tcp);

                // Set a timeout to avoid hanging indefinitely
                var connectTask = masterSocket.ConnectAsync(masterHost, masterPort);
                var timeoutTask = Task.Delay(5000); // 5 second timeout

                var completedTask = await Task.WhenAny(connectTask, timeoutTask);
                if (completedTask == timeoutTask)
                {
                    Console.WriteLine($"Connection to master timed out after 5 seconds");
                    return false;
                }

                await connectTask; // Will throw if connection failed

                Console.WriteLine($"Connected to master {masterHost}:{masterPort}");

                string pingStr = "*1\r\n$4\r\nPING\r\n";
                await SendResponseAsync(pingStr, masterSocket);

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

        private async Task SendResponseAsync(string response, Socket socket)
        {
            byte[] responseBytes = Encoding.UTF8.GetBytes(response);
            await socket.SendAsync(new ArraySegment<byte>(responseBytes), SocketFlags.None);
        }
    }
}