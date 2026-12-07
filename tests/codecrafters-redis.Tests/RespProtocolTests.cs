using System.Buffers;
using System.IO.Pipelines;
using System.Text;
using codecrafters_redis.src.Protocol;

namespace codecrafters_redis.Tests;

public class RespProtocolTests
{
    [Fact]
    public void FormatterEncodesCommandWithEmptyArgument()
    {
        Assert.Equal("*3\r\n$3\r\nSET\r\n$3\r\nkey\r\n$0\r\n\r\n",
            RespFormatter.FormatCommand("SET", "key", ""));
    }

    [Fact]
    public void FormatterDistinguishesNullAndEmptyBulkStrings()
    {
        Assert.Equal("$-1\r\n", RespFormatter.BulkString((string)null!));
        Assert.Equal("$0\r\n\r\n", RespFormatter.BulkString(""));
        Assert.Equal("*0\r\n", RespFormatter.Array());
        Assert.Equal(":-42\r\n", RespFormatter.Integer(-42));
        Assert.Equal("-ERR message\r\n", RespFormatter.Error("ERR message"));
    }

    [Fact]
    public void BulkStringLengthIsUtf8ByteCount()
    {
        Assert.Equal("$2\r\né\r\n", RespFormatter.BulkString("é"));
    }

    [Fact]
    public void ParserConsumesOneCommandAndPreservesPipelinedData()
    {
        const string first = "*2\r\n$4\r\nECHO\r\n$2\r\nhi\r\n";
        const string second = "*1\r\n$4\r\nPING\r\n";
        var buffer = new ReadOnlySequence<byte>(Encoding.ASCII.GetBytes(first + second));
        var parser = new RespParser();

        Assert.True(parser.TryParseRESP(ref buffer, out var command, out var consumed));
        Assert.Equal(new[] { "ECHO", "hi" }, command);
        Assert.Equal(first.Length, consumed);
        Assert.Equal(second, Encoding.ASCII.GetString(buffer.ToArray()));
        Assert.True(parser.TryParseRESP(ref buffer, out command, out consumed));
        Assert.Equal(new[] { "PING" }, command);
        Assert.Equal(second.Length, consumed);
        Assert.True(buffer.IsEmpty);
    }

    [Fact]
    public void ParserUsesBulkLengthWhenArgumentContainsLineBreaks()
    {
        const string input = "*2\r\n$4\r\nECHO\r\n$12\r\nhello\r\nworld\r\n";
        var buffer = new ReadOnlySequence<byte>(Encoding.UTF8.GetBytes(input));

        Assert.True(new RespParser().TryParseRESP(ref buffer, out var command, out var consumed));
        Assert.Equal(new[] { "ECHO", "hello\r\nworld" }, command);
        Assert.Equal(Encoding.UTF8.GetByteCount(input), consumed);
        Assert.True(buffer.IsEmpty);
    }

    [Fact]
    public void ParserPreservesEveryIncompletePrefixAndDecodesUtf8()
    {
        var input = Encoding.UTF8.GetBytes("*2\r\n$4\r\nECHO\r\n$2\r\né\r\n");
        var parser = new RespParser();
        for (int length = 0; length < input.Length; length++)
        {
            var buffer = new ReadOnlySequence<byte>(input.AsMemory(0, length));
            Assert.False(parser.TryParseRESP(ref buffer, out var command, out var consumed));
            Assert.Empty(command);
            Assert.Equal(0, consumed);
            Assert.Equal(input.AsSpan(0, length).ToArray(), buffer.ToArray());
        }

        var complete = new ReadOnlySequence<byte>(input);
        Assert.True(parser.TryParseRESP(ref complete, out var parsed, out var bytesConsumed));
        Assert.Equal(new[] { "ECHO", "é" }, parsed);
        Assert.Equal(input.Length, bytesConsumed);
    }

    [Fact]
    public void ParserRejectsInvalidBulkTerminatorWithoutConsumingInput()
    {
        var input = Encoding.UTF8.GetBytes("*1\r\n$4\r\nPINGxx");
        var buffer = new ReadOnlySequence<byte>(input);
        Assert.False(new RespParser().TryParseRESP(ref buffer, out var command, out var consumed));
        Assert.Empty(command);
        Assert.Equal(0, consumed);
        Assert.Equal(input, buffer.ToArray());
    }

    [Theory]
    [InlineData("")]
    [InlineData("*2\r\n$4\r\nECHO\r\n$2\r\nh")]
    [InlineData("*1\r\n$4\r\nPIN")]
    public void ParserPreservesIncompleteCommand(string input)
    {
        var buffer = new ReadOnlySequence<byte>(Encoding.ASCII.GetBytes(input));

        Assert.False(new RespParser().TryParseRESP(ref buffer, out _, out var consumed));
        Assert.Equal(0, consumed);
        Assert.Equal(input, Encoding.ASCII.GetString(buffer.ToArray()));
    }

    [Fact]
    public async Task ReaderWaitsForRemainderOfFragmentedCommand()
    {
        var pipe = new Pipe();
        var reader = new RespReader(pipe.Reader, "test");
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        try
        {
            await pipe.Writer.WriteAsync(Encoding.ASCII.GetBytes("*2\r\n$4\r\nECHO\r\n$2\r\nh"));
            var pending = reader.ReadCommandAsync(timeout.Token);
            Assert.False(pending.IsCompleted);

            await pipe.Writer.WriteAsync(Encoding.ASCII.GetBytes("i\r\n"));
            Assert.Equal(new[] { "ECHO", "hi" }, await pending);
        }
        finally
        {
            await pipe.Writer.CompleteAsync();
            await pipe.Reader.CompleteAsync();
        }
    }

    [Fact]
    public async Task ReaderReturnsPipelinedCommandsWithTheirByteSizes()
    {
        var pipe = new Pipe();
        var reader = new RespReader(pipe.Reader, "test");
        const string first = "*1\r\n$4\r\nPING\r\n";
        const string second = "*2\r\n$4\r\nECHO\r\n$2\r\nhi\r\n";
        try
        {
            await pipe.Writer.WriteAsync(Encoding.ASCII.GetBytes(first + second));
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var commands = await reader.ReadAllAvailableCommandsWithSizeAsync(timeout.Token);

            Assert.Equal(2, commands.Count);
            Assert.Equal(new[] { "PING" }, commands[0].Command);
            Assert.Equal(first.Length, commands[0].ByteSize);
            Assert.Equal(new[] { "ECHO", "hi" }, commands[1].Command);
            Assert.Equal(second.Length, commands[1].ByteSize);
        }
        finally
        {
            await pipe.Writer.CompleteAsync();
            await pipe.Reader.CompleteAsync();
        }
    }
}
