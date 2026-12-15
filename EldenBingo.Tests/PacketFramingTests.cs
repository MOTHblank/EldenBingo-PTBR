using MessagePack;
using Neto.Shared;
using Xunit;

namespace EldenBingo.Tests;

public class PacketFramingTests
{
    private sealed class Reader : NetObjectHandler<ClientModel>
    {
        public Task<Packet?[]> Read(Stream stream, CancellationTokenSource cancellation) =>
            ReadPackets(stream, cancellation);

        public byte[] Encode(Packet packet)
        {
            var payload = MessagePackSerializer.Serialize(packet, GetMessagePackOptions());
            return BitConverter.GetBytes(payload.Length).Concat(payload).ToArray();
        }
    }

    private sealed class ChunkedStream(byte[] bytes) : MemoryStream(bytes)
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            base.ReadAsync(buffer[..Math.Min(1, buffer.Length)], cancellationToken);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(262145)]
    public async Task InvalidLengthCancelsOnlyTheConnection(int size)
    {
        var reader = new Reader();
        var errors = new List<string>();
        var statuses = new List<string>();
        reader.OnError += (_, args) => errors.Add(args.Message);
        reader.OnStatus += (_, args) => statuses.Add(args.Message);
        using var cancellation = new CancellationTokenSource();
        using var stream = new MemoryStream(BitConverter.GetBytes(size));

        Assert.Empty(await reader.Read(stream, cancellation));
        Assert.True(cancellation.IsCancellationRequested);
        Assert.Empty(errors);
        Assert.Single(statuses);
    }

    [Fact]
    public async Task FragmentedHeaderAndPayloadAreReadCompletely()
    {
        var reader = new Reader();
        using var cancellation = new CancellationTokenSource();
        var original = new Packet();
        using var stream = new ChunkedStream(reader.Encode(original));
        var packet = Assert.Single(await reader.Read(stream, cancellation));
        Assert.NotNull(packet);
        Assert.Equal(original.PacketType, packet.PacketType);
        Assert.False(cancellation.IsCancellationRequested);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public async Task TruncatedFramesCancelTheConnection(int bytes)
    {
        var reader = new Reader();
        using var cancellation = new CancellationTokenSource();
        using var stream = new MemoryStream(BitConverter.GetBytes(10).Concat(new byte[10]).Take(bytes).ToArray());
        Assert.Empty(await reader.Read(stream, cancellation));
        Assert.True(cancellation.IsCancellationRequested);
    }
}
