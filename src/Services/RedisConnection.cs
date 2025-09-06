using codecrafters_redis.src.Protocol;
using codecrafters_redis.src.Transport;
using System.Buffers;
using System.IO.Pipelines;
using System.Net;
using System.Text;

public class RedisConnection : IDisposable
{
    private readonly SocketTransport _transport;
    private readonly RespReader _respReader;
    private readonly RespWriter _respWriter;
    private readonly string _connectionId;
    private volatile bool _disposed = false;

    public string ConnectionId => _connectionId;
    public bool IsConnected => _transport.IsConnected && !_disposed;
    public EndPoint? GetRemoteEndPoint() => _transport.RemoteEndPoint;

    public RedisConnection(SocketTransport transport)
    {
        _transport = transport;
        _connectionId = Guid.NewGuid().ToString("N")[..8];
        _respReader = new RespReader(_transport.ReceiveReader, _connectionId);
        _respWriter = new RespWriter(_transport.SendWriter, _connectionId);
    }

    public async Task<List<string>?> ReadCommandAsync(CancellationToken cancellationToken)
    {
        Console.WriteLine($"[DEBUG] {_connectionId} - Starting ReadCommandAsync");
        var result = await _respReader.ReadCommandAsync();
        Console.WriteLine($"[DEBUG] {_connectionId} - ReadCommandAsync result: {result?.Count ?? 0} items");
        return result;
    }

    public async Task<List<List<string>>> ReadAllAvailableCommandsAsync()
    {
        return await _respReader.ReadAllAvailableCommandsAsync();
    }

    public async Task WriteResponseAsync(string response, CancellationToken cancellationToken)
    {
        if (_disposed) return;
        await _respWriter.WriteResponseAsync(response);
    }

    public async Task SendRawDataAsync(byte[] data)
    {
        if (_disposed) return;
        await _transport.SendWriter.WriteAsync(data);
        await _transport.SendWriter.FlushAsync();
    }

    public async Task<byte[]> ReceiveRawDataAsync()
    {
        if (_disposed) return new byte[0];
        ReadResult reader = await _transport.ReceiveReader.ReadAsync();
        var buffer = reader.Buffer;
        if (buffer.Length > 0)
        {
            byte[] data = buffer.ToArray();
            _transport.ReceiveReader.AdvanceTo(buffer.End);
            return data;
        }
        return new byte[0];
    }

    public async Task<byte[]> ReceiveRdbFileAsync()
    {
        ReadResult result = await _transport.ReceiveReader.ReadAsync();
        var buffer = result.Buffer;

        var allData = buffer.ToArray();

        string dataString = Encoding.UTF8.GetString(allData);
        int headerEnd = dataString.IndexOf("\r\n");
        string sizeLine = dataString.Substring(0, headerEnd);
        int rdbSize = int.Parse(sizeLine.Substring(1));

        int totalRdbBytes = (headerEnd + 2) + rdbSize;

        byte[] rdbData = new byte[rdbSize];
        Array.Copy(allData, headerEnd + 2, rdbData, 0, rdbSize);

        var consumed = buffer.GetPosition(totalRdbBytes);
        _transport.ReceiveReader.AdvanceTo(consumed);

        return rdbData;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        Console.WriteLine($"[DEBUG] Disposing connection {_connectionId}");
        try
        {
            _transport?.Dispose();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ERROR] Error disposing connection {_connectionId}: {ex.Message}");
        }
    }
}