using codecrafters_redis.src.Protocol;
using System.Buffers;
using System.IO.Pipelines;
using System.Net.Sockets;
using System.Text;

public class RedisConnection : IDisposable
{
    private readonly Socket _socket;
    private readonly Pipe _pipe;
    private readonly RespParser _respParser;
    private readonly CancellationTokenSource _cancellationTokenSource = new();
    private Task? _backgroundTask;
    private volatile bool _disposed = false;

    public bool IsConnected => !_disposed && _socket?.Connected == true;

    public Socket Socket => _socket;

    public RedisConnection(Socket socket)
    {
        _socket = socket;
        _pipe = new Pipe();
        _respParser = new RespParser();
    }

    public void Start()
    {
        _backgroundTask = FillPipeAsync();
    }

    public async Task<List<string>> ReadCommandAsync()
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

        _pipe.Reader.AdvanceTo(buffer.Start, buffer.End);
        Console.WriteLine("[DEBUG] ReadCommandAsync - No complete command, waiting more...");
        throw new InvalidOperationException("No complete command available");
    }

    public async Task WriteResponseAsync(string response)
    {
        //ThrowIfDisposed();
        Console.WriteLine("[DEBUG] WriteResponseAsync - Send back ...");
        byte[] responseBytes = Encoding.UTF8.GetBytes(response);
        await _socket.SendAsync(new ArraySegment<byte>(responseBytes), SocketFlags.None);
    }

    private async Task FillPipeAsync() 
    {
        const int minimumBufferSize = 512;

        try
        {
            while (!_cancellationTokenSource.Token.IsCancellationRequested)
            {
                Memory<byte> memory = _pipe.Writer.GetMemory(minimumBufferSize);
                int bytesRead = await _socket.ReceiveAsync(memory, SocketFlags.None);
                if (bytesRead == 0)
                {
                    break;
                }
                _pipe.Writer.Advance(bytesRead);

                FlushResult result = await _pipe.Writer.FlushAsync();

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
            await _pipe.Writer.CompleteAsync();
        }
    }

    public async Task SendRawDataAsync(byte[] data)
    {
        await _socket.SendAsync(new ArraySegment<byte>(data), SocketFlags.None);
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
            throw new ObjectDisposedException(nameof(RedisConnection));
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