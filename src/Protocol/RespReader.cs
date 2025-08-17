using System.Buffers;
using System.IO.Pipelines;

namespace codecrafters_redis.src.Protocol
{
    public class RespReader
    {
        private readonly PipeReader _reader;
        private readonly RespParser _respParser;
        private readonly string _connectionId;

        public RespReader(PipeReader reader, string connectionId)
        {
            _reader = reader;
            _respParser = new RespParser();
            _connectionId = connectionId;
        }

        public async Task<List<string>?> ReadCommandAsync()
        {
            try
            {
                Console.WriteLine($"[DEBUG] {_connectionId} - RespReader waiting for data...");
            
                while (true)
                {
                    ReadResult result = await _reader.ReadAsync();
                    Console.WriteLine($"[DEBUG] {_connectionId} - Received {result.Buffer.Length} bytes, IsCompleted: {result.IsCompleted}");

                    if (result.IsCompleted && result.Buffer.IsEmpty)
                    {
                        Console.WriteLine($"[DEBUG] Connection {_connectionId} - No more data available");
                        return null;
                    }

                    ReadOnlySequence<byte> buffer = result.Buffer;
                    SequencePosition consumed = buffer.Start;
                    SequencePosition examined = buffer.End;

                    try
                    {
                        if (_respParser.TryParseRESP(ref buffer, out var command))
                        {
                            consumed = buffer.Start;
                            Console.WriteLine($"[DEBUG] Connection {_connectionId} - Parsed command: {string.Join(" ", command)}");
                            return command;
                        }
                        else
                        {
                            examined = buffer.End;
                            Console.WriteLine($"[DEBUG] Connection {_connectionId} - Incomplete command, need more data");
                        }
                    }
                    finally
                    {
                        _reader.AdvanceTo(consumed, examined);
                    }

                    if (result.IsCompleted)
                    {
                        Console.WriteLine($"[DEBUG] Connection {_connectionId} - Stream completed");
                        break;
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] Connection {_connectionId} - ReadCommandAsync failed: {ex.Message}");
            }

            return null;
        }

        public async Task<List<List<string>>> ReadAllAvailableCommandsAsync()
        {
            var commands = new List<List<string>>();

            try
            {
                while (true)
                {
                    ReadResult result = await _reader.ReadAsync();
                    if (result.IsCompleted && result.Buffer.IsEmpty)
                        break;

                    ReadOnlySequence<byte> buffer = result.Buffer;
                    SequencePosition consumed = buffer.Start;
                    SequencePosition examined = buffer.End;

                    while (_respParser.TryParseRESP(ref buffer, out var command))
                    {
                        commands.Add(command);
                        consumed = buffer.Start;
                    }

                    _reader.AdvanceTo(consumed, examined);


                    if (commands.Count > 0) return commands;

                    if (result.IsCompleted) break;
                }
            }
            catch (Exception ex) { /* handling */ }

            return commands;
        }
    }
}