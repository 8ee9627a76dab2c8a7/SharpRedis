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

        public async Task<List<string>?> ReadCommandAsync(CancellationToken cancellationToken = default)
        {
            await _readSemaphore.WaitAsync(cancellationToken);
            try
            {

                while (true)
                {
                    ReadResult result = await _reader.ReadAsync(cancellationToken);

                    if (result.IsCompleted && result.Buffer.IsEmpty)
                    {
                        return null;
                    }

                    ReadOnlySequence<byte> buffer = result.Buffer;
                    SequencePosition consumed = buffer.Start;
                    SequencePosition examined = buffer.End;
                    List<string>? command = null;

                    try
                    {
                        if (_respParser.TryParseRESP(ref buffer, out command, out int bytesConsumed))
                        {
                            consumed = buffer.Start;
                            return command;
                        }
                        else
                        {
                            examined = buffer.End;
                        }
                    }
                    finally
                    {

                        // Si c'est FULLRESYNC, ne pas examiner au-delà du consumed
                        if (command != null && command.Count > 0 && command[0].StartsWith("FULLRESYNC", StringComparison.OrdinalIgnoreCase))
                        {
                            _reader.AdvanceTo(consumed, consumed);
                        }
                        else
                        {
                            _reader.AdvanceTo(consumed, examined);
                        }
                    }

                    if (result.IsCompleted)
                    {
                        break;
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception)
            {
                // Error reading command - return null to signal connection issue
            }
            finally
            {
                _readSemaphore.Release();
            }

            return null;
        }

        public Task<List<string>?> ReadCommandAsync()
        {
            return ReadCommandAsync(CancellationToken.None);
        }

        public async Task<List<List<string>>> ReadAllAvailableCommandsAsync()
        {
            var commandsWithSize = await ReadAllAvailableCommandsWithSizeAsync();
            return commandsWithSize.Select(c => c.Command).ToList();
        }

        public async Task<List<RespCommand>> ReadAllAvailableCommandsWithSizeAsync(CancellationToken cancellationToken = default)
        {
            await _readSemaphore.WaitAsync();
            var commands = new List<RespCommand>();
            try
            {
                while (true)
                {
                    ReadResult result = await _reader.ReadAsync(cancellationToken);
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
                return new List<RespCommand>();
            }
            finally
            {
                _readSemaphore.Release();
            }

        }

        public async Task<byte[]> ReadRdbFileAsync(CancellationToken cancellationToken = default)
        {
            await _readSemaphore.WaitAsync();
            try
            {
                ReadResult result = await _reader.ReadAsync(cancellationToken);
                var buffer = result.Buffer;

                var reader = new SequenceReader<byte>(buffer);

                if (!reader.TryReadTo(out ReadOnlySequence<byte> headerBytes, (byte)'\n'))
                {
                    throw new InvalidOperationException("RDB header delimiter not found");
                }

                string sizeLine = Encoding.UTF8.GetString(headerBytes).TrimEnd('\r');

                if (!sizeLine.StartsWith("$"))
                {
                    throw new InvalidOperationException($"Invalid RDB header: {sizeLine}");
                }

                int rdbSize = int.Parse(sizeLine.Substring(1));

                if (reader.Remaining < rdbSize)
                {
                    throw new InvalidOperationException($"Not enough data for RDB. Need {rdbSize}, have {reader.Remaining}");
                }

                var rdbSlice = reader.UnreadSequence.Slice(0, rdbSize);
                byte[] rdbData = rdbSlice.ToArray();

                reader.Advance(rdbSize);

                _reader.AdvanceTo(reader.Position, reader.Position);
                return rdbData;
            }
            catch (Exception ex)
            {
                throw;
            }
            finally
            {
                _readSemaphore.Release();
            }
        }
    }
}