using codecrafters_redis.src.Protocol;
using System.Buffers;
using System.IO.Pipelines;
using System.Net.Sockets;
using System.Text;

public class RedisConnection : IDisposable
{
    
    private readonly RespParser _respParser;
    

    public RedisConnection(Socket socket)
    {
        _respParser = new RespParser();
    }


    

    public async Task WriteResponseAsync(string response)
    {
        //ThrowIfDisposed();
        Console.WriteLine("[DEBUG] WriteResponseAsync - Send back ...");
        byte[] responseBytes = Encoding.UTF8.GetBytes(response);
        await _socket.SendAsync(new ArraySegment<byte>(responseBytes), SocketFlags.None);
    }

    

    

    
}