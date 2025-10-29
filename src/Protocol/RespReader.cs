using System.Buffers;
using System.IO.Pipelines;
using System.Text;

namespace codecrafters_redis.src.Protocol
{
    public class RespReader
    {
        private readonly PipeReader _reader;
        private readonly RespParser _respParser;
        private readonly string _connectionId;
        private readonly SemaphoreSlim _readSemaphore = new SemaphoreSlim(1, 1);

        public RespReader(PipeReader reader, string connectionId)
        {
            _reader = reader;
            _respParser = new RespParser();
            _connectionId = connectionId;
        }

        public async Task<List<string>?> ReadCommandAsync()
        {
            await _readSemaphore.WaitAsync();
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
                        if (_respParser.TryParseRESP(ref buffer, out var command, out int bytesConsumed))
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
            finally
            {
                _readSemaphore.Release();
            }

            return null;
        }

        public async Task<List<List<string>>> ReadAllAvailableCommandsAsync()
        {
            var commandsWithSize = await ReadAllAvailableCommandsWithSizeAsync();
            return commandsWithSize.Select(c => c.Command).ToList();
        }

        public async Task<List<RespCommand>> ReadAllAvailableCommandsWithSizeAsync()
        {
            await _readSemaphore.WaitAsync();
            var commands = new List<RespCommand>();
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
                    while (_respParser.TryParseRESP(ref buffer, out var command, out int bytesConsumed))
                    {
                        commands.Add(new RespCommand
                        {
                            Command = command,
                            ByteSize = bytesConsumed
                        });
                        consumed = buffer.Start;
                    }
                    _reader.AdvanceTo(consumed, examined);
                    if (commands.Count > 0) return commands;
                    if (result.IsCompleted) break;
                }

                return commands;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] {_connectionId} - ReadAllAvailableCommandsWithSizeAsync failed: {ex.Message}");
                return new List<RespCommand>();
            }
            finally
            {
                _readSemaphore.Release();
            }
            
        }

        public async Task<byte[]> ReadRdbFileAsync()
        {
            await _readSemaphore.WaitAsync();
            try
            {
                Console.WriteLine("[DEBUG] ReadRdbFileAsync - Starting");
                ReadResult result = await _reader.ReadAsync();
                var buffer = result.Buffer;

                Console.WriteLine($"[DEBUG] ReadRdbFileAsync - Buffer length: {buffer.Length}");
                var allData = buffer.ToArray();

                string dataString = Encoding.UTF8.GetString(allData);
                Console.WriteLine($"[DEBUG] ReadRdbFileAsync - Data preview: {dataString.Substring(0, Math.Min(50, dataString.Length)).Replace("\r\n", "\\r\\n")}");

                int headerEnd = dataString.IndexOf("\r\n");
                if (headerEnd == -1)
                {
                    Console.WriteLine("[ERROR] No \\r\\n found in data!");
                    throw new InvalidOperationException("RDB header delimiter not found");
                }

                string sizeLine = dataString.Substring(0, headerEnd);
                Console.WriteLine($"[DEBUG] ReadRdbFileAsync - Header: {sizeLine}");
                int rdbSize = int.Parse(sizeLine.Substring(1));

                int totalRdbBytes = (headerEnd + 2) + rdbSize;
                Console.WriteLine($"[DEBUG] ReadRdbFileAsync - RDB size: {rdbSize}, Total to consume: {totalRdbBytes}, Buffer has: {buffer.Length}");

                byte[] rdbData = new byte[rdbSize];
                Array.Copy(allData, headerEnd + 2, rdbData, 0, rdbSize);

                var consumed = buffer.GetPosition(totalRdbBytes);
                _reader.AdvanceTo(consumed);

                return rdbData;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] ReadRdbFileAsync failed: {ex.Message}");
                throw;
            }
            finally
            {
                _readSemaphore.Release();
            }
        }
    }
}