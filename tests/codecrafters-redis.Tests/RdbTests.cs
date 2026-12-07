using System.Buffers.Binary;
using System.Text;
using codecrafters_redis.src.Rdb;

namespace codecrafters_redis.Tests;

public class RdbTests
{
    [Theory]
    [InlineData(new byte[] { 0x3f }, 63)]
    [InlineData(new byte[] { 0x40, 0x40 }, 64)]
    [InlineData(new byte[] { 0x7f, 0xff }, 16383)]
    [InlineData(new byte[] { 0x80, 0, 0, 0x40, 0 }, 16384)]
    public void ReadsEncodedLengths(byte[] bytes, int expected)
    {
        using var reader = new RdbReader(new MemoryStream(bytes));
        var (length, specialEncoding) = reader.ReadLengthEncodedValue();

        Assert.Equal(expected, length);
        Assert.Null(specialEncoding);
    }

    [Theory]
    [InlineData(new byte[] { 0xc0, 42 }, "42")]
    [InlineData(new byte[] { 0xc1, 0xfe, 0xff }, "-2")]
    [InlineData(new byte[] { 0xc2, 0x78, 0x56, 0x34, 0x12 }, "305419896")]
    [InlineData(new byte[] { 3, 0x66, 0x6f, 0x6f }, "foo")]
    public void ReadsEncodedStrings(byte[] bytes, string expected)
    {
        using var reader = new RdbReader(new MemoryStream(bytes));
        Assert.Equal(expected, reader.ReadRdbString());
    }

    [Fact]
    public void TruncatedLengthAndExactReadThrow()
    {
        using var lengthReader = new RdbReader(new MemoryStream([0x80, 0x00]));
        using var bytesReader = new RdbReader(new MemoryStream([1]));
        Assert.Throws<EndOfStreamException>(() => lengthReader.ReadLengthEncodedValue());
        Assert.Throws<EndOfStreamException>(() => bytesReader.ReadExactBytes(2));
    }

    [Fact]
    public void TruncatedStringThrowsInsteadOfReturningPartialValue()
    {
        using var reader = new RdbReader(new MemoryStream([3, (byte)'a']));
        Assert.Throws<EndOfStreamException>(() => reader.ReadRdbString());
    }

    [Theory]
    [InlineData(new byte[] { 0xc1, 0x01 })]
    [InlineData(new byte[] { 0xc2, 0x01, 0x02, 0x03 })]
    public void TruncatedEncodedIntegerThrowsEndOfStream(byte[] bytes)
    {
        using var reader = new RdbReader(new MemoryStream(bytes));
        Assert.Throws<EndOfStreamException>(() => reader.ReadRdbString());
    }

    [Theory]
    [InlineData("WRONG0011", typeof(InvalidDataException))]
    [InlineData("REDIS0010", typeof(NotSupportedException))]
    public void ParserRejectsInvalidHeaderOrVersion(string header, Type exceptionType)
    {
        using var reader = new RdbReader(new MemoryStream(Encoding.ASCII.GetBytes(header)));
        Assert.Throws(exceptionType, () => new RdbParser(reader).Parse());
    }

    [Fact]
    public void ParserSkipsExpiredEntryButKeepsFollowingEntry()
    {
        using var data = new MemoryStream();
        using (var writer = new BinaryWriter(data, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(Encoding.ASCII.GetBytes("REDIS0011"));
            writer.Write((byte)RdbOpCode.ExpireTimeMillis);
            Span<byte> timestamp = stackalloc byte[8];
            BinaryPrimitives.WriteUInt64LittleEndian(timestamp, 1);
            writer.Write(timestamp);
            WriteEntry(writer, "old", "expired");
            WriteEntry(writer, "live", "value");
            writer.Write((byte)RdbOpCode.EOF);
            writer.Write(new byte[8]);
        }
        data.Position = 0;
        using var reader = new RdbReader(data);

        var entries = new RdbParser(reader).Parse();

        Assert.Single(entries);
        Assert.Equal("value", entries["live"]);
    }

    private static void WriteEntry(BinaryWriter writer, string key, string value)
    {
        writer.Write((byte)RdbOpCode.String);
        writer.Write((byte)key.Length);
        writer.Write(Encoding.UTF8.GetBytes(key));
        writer.Write((byte)value.Length);
        writer.Write(Encoding.UTF8.GetBytes(value));
    }
}
