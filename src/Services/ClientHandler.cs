using codecrafters_redis.src.Protocol;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO.Pipelines;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Services
{
    public class ClientHandler
    {
        private readonly CommandProcessor _commandProcessor;

        public ClientHandler(bool isReplica)
        {
            _commandProcessor = new CommandProcessor(isReplica);
        }

        public async Task ProcessClientAsync(Socket socket)
        {
            var pipe = new Pipe();
            Task writing = FillPipeAsync(socket, pipe.Writer);
            Task reading = ReadPipeAsync(pipe.Reader, socket);

            await Task.WhenAll(reading, writing);
        }

        private async Task FillPipeAsync(Socket socket, PipeWriter writer)
        {
            const int minimumBufferSize = 512;

            try
            {
                while (true)
                {
                    Memory<byte> memory = writer.GetMemory(minimumBufferSize);
                    int bytesRead = await socket.ReceiveAsync(memory, SocketFlags.None);
                    if (bytesRead == 0)
                    {
                        break;
                    }
                    writer.Advance(bytesRead);

                    FlushResult result = await writer.FlushAsync();

                    if (result.IsCompleted)
                    {
                        break;
                    }
                }
            }
            catch (SocketException ex)
            {
                Console.WriteLine($"SocketException: {ex.Message}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception: {ex.Message}");
            }
            finally
            {
                await writer.CompleteAsync();
            }
        }

        private async Task ReadPipeAsync(PipeReader reader, Socket socket)
        {
            var respParser = new RespParser();

            try
            {
                while (true)
                {
                    ReadResult result = await reader.ReadAsync();
                    ReadOnlySequence<byte> buffer = result.Buffer;

                    while (respParser.TryParseRESP(ref buffer, out var lines))
                    {
                        var response = await _commandProcessor.ProcessCommandAsync(lines);
                        await SendResponseAsync(response, socket);
                    }

                    reader.AdvanceTo(buffer.Start, buffer.End);

                    if (result.IsCompleted)
                    {
                        break;
                    }
                }
            }
            catch (SocketException ex)
            {
                Console.WriteLine($"SocketException: {ex.Message}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Exception: {ex.Message}");
            }
            finally
            {
                await reader.CompleteAsync();
            }
        }

        private async Task SendResponseAsync(string response, Socket socket)
        {
            byte[] responseBytes = Encoding.UTF8.GetBytes(response);
            await socket.SendAsync(new ArraySegment<byte>(responseBytes), SocketFlags.None);
        }
    }
}
