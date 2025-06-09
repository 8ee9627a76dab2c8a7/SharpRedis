using codecrafters_redis.src.Protocol;
using System;
using System.Buffers;
using System.Collections.Generic;
using System.IO.Pipelines;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using static System.Net.Mime.MediaTypeNames;

namespace codecrafters_redis.src.Transport
{
    public class SocketTransport
    {
        private readonly Socket _socket;
        private readonly Pipe _pipe;
        private readonly CancellationTokenSource _cancellationTokenSource = new();

        private volatile bool _disposed = false;

        private Task? _backgroundTask;

        public EndPoint? LocalEndPoint { get; }
        public EndPoint? RemoteEndPoint { get; }

        public PipeWriter Input => _pipe.Writer;
        public PipeReader Output => _pipe.Reader;

        public bool IsConnected => _socket?.Connected == true;
        public Socket Socket => _socket;

        public SocketTransport(Socket socket) 
        {
            _socket = socket;
            _pipe = new Pipe();
            LocalEndPoint = _socket.LocalEndPoint;
            RemoteEndPoint = _socket.RemoteEndPoint;
        }

        private async Task DoReceive()
        {
            const int minimumBufferSize = 512;

            try
            {
                while (!_cancellationTokenSource.Token.IsCancellationRequested)
                {
                    Memory<byte> memory = Input.GetMemory(minimumBufferSize);
                    int bytesRead = await _socket.ReceiveAsync(memory, SocketFlags.None);
                    if (bytesRead == 0)
                    {
                        break;
                    }
                    Input.Advance(bytesRead);

                    FlushResult result = await Input.FlushAsync();

                    if (result.IsCompleted)
                    {
                        break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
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
                await Input.CompleteAsync();
            }
        }

        public async Task<List<string>> DoSend()
        {
            Console.WriteLine("[DEBUG] ReadCommandAsync - Starting");
            //ThrowIfDisposed();
            ReadResult result = await _pipe.Reader.ReadAsync();
            Console.WriteLine($"[DEBUG] ReadCommandAsync - Got {result.Buffer.Length} bytes");
            ReadOnlySequence<byte> buffer = result.Buffer;

            var bytes = buffer.ToArray();
            var content = System.Text.Encoding.UTF8.GetString(bytes);
            Console.WriteLine($"[DEBUG] Raw content: {content}");
            Console.WriteLine($"[DEBUG] Raw bytes: {string.Join(" ", bytes.Select(b => b.ToString("X2")))}");

            if (_respParser.TryParseRESP(ref buffer, out var command))
            {
                Console.WriteLine($"[DEBUG] ReadCommandAsync - Parsed command: {string.Join(" ", command)}");
                _pipe.Reader.AdvanceTo(buffer.Start, buffer.End);
                return command;
            }

            _pipe.Reader.AdvanceTo(buffer.Start);
            Console.WriteLine("[DEBUG] ReadCommandAsync - No complete command, waiting more...");
            throw new InvalidOperationException("No complete command available");
        }

        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(SocketTransport));
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            try { _cancellationTokenSource.Cancel(); } catch { }

            try { _backgroundTask?.Wait(TimeSpan.FromSeconds(2)); } catch { }

            try { _pipe?.Writer.Complete(); _pipe?.Reader.Complete(); } catch { }
            try { _socket?.Shutdown(SocketShutdown.Both); } catch { }
            try { _socket?.Dispose(); _cancellationTokenSource?.Dispose(); } catch { }

            GC.SuppressFinalize(this);
        }
    }
}
