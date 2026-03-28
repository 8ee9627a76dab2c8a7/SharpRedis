using System.IO.Pipelines;
using System.Text;
using System.Threading.Tasks;

namespace codecrafters_redis.src.Protocol;

public class RespWriter
{
    private readonly PipeWriter _writer;
    private readonly string _connectionId;
    public RespWriter(PipeWriter writer, string connectionId) 
    {
        _writer = writer;
        _connectionId = connectionId;
    }
    public async Task WriteResponseAsync(string response)
    {
        try
        {
            var bytes = Encoding.UTF8.GetBytes(response);
            var memory = _writer.GetMemory(bytes.Length);
            bytes.CopyTo(memory);
            _writer.Advance(bytes.Length);

            await _writer.FlushAsync();
        }
        catch (Exception ex)
        {
        }
    }
}
