using System.Buffers;
using MessagePack;
using Neto.Shared;
using Xunit;

namespace EldenBingo.Tests;

public class PacketFormatterTests
{
    private static readonly PacketFormatter Formatter = new(name =>
        name == typeof(string).FullName ? typeof(string) : null);

    [Fact]
    public void RegisteredObjectRoundTrips()
    {
        var buffer = new ArrayBufferWriter<byte>();
        var writer = new MessagePackWriter(buffer);
        Formatter.Serialize(ref writer, new Packet("test"), MessagePackSerializerOptions.Standard);
        writer.Flush();

        var packet = Decode(buffer.WrittenMemory);
        Assert.Equal(PacketTypes.ObjectData, packet.PacketType);
        Assert.Equal("test", Assert.IsType<string>(Assert.Single(packet.Objects)));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(1)]
    [InlineData(int.MaxValue)]
    public void RejectsObjectCountThatDoesNotMatchArrayLength(int count)
    {
        var buffer = new ArrayBufferWriter<byte>();
        var writer = new MessagePackWriter(buffer);
        writer.WriteArrayHeader(2);
        writer.Write((byte)PacketTypes.ObjectData);
        writer.Write(count);
        writer.Flush();
        Assert.Throws<MessagePackSerializationException>(() => Decode(buffer.WrittenMemory));
    }

    [Fact]
    public void RejectsNullPacket()
    {
        Assert.Throws<ArgumentNullException>(SerializeNull);
    }

    private static void SerializeNull()
    {
        var buffer = new ArrayBufferWriter<byte>();
        var writer = new MessagePackWriter(buffer);
        Formatter.Serialize(ref writer, null, MessagePackSerializerOptions.Standard);
    }

    private static Packet Decode(ReadOnlyMemory<byte> bytes)
    {
        var reader = new MessagePackReader(bytes);
        return Formatter.Deserialize(ref reader, MessagePackSerializerOptions.Standard);
    }
}
