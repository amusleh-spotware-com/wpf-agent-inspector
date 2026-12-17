using System.IO;
using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.UnitTests;

public sealed class ProtocolTests
{
    [Fact]
    public async Task Request_RoundTripsThroughAFrame()
    {
        var request = new AgentRequest(42, "get_tree", [new("element", "#Saveé"), new("depth", "3")]);
        var decoded = AgentRequest.Decode(await FrameOfAsync(request.Encode(new WireWriter(8))));

        Assert.Equal(42u, decoded.Id);
        Assert.Equal("get_tree", decoded.Command);
        Assert.Equal([new("element", "#Saveé"), new("depth", "3")], decoded.Arguments);
    }

    [Fact]
    public async Task Reply_RoundTripsTextAndBinary()
    {
        var payload = Enumerable.Range(0, 70_000).Select(static index => (byte)index).ToArray();
        var reply = new AgentReply(7, true, new string('x', 300) + "…", payload);
        var decoded = AgentReply.Decode(await FrameOfAsync(reply.Encode(new WireWriter(16))));

        Assert.Equal(7u, decoded.Id);
        Assert.True(decoded.Succeeded);
        Assert.Equal(reply.Text, decoded.Text);
        Assert.Equal(payload, decoded.Binary);
    }

    [Fact]
    public async Task Reply_WithoutBinary_DecodesNull()
    {
        var decoded = AgentReply.Decode(await FrameOfAsync(new AgentReply(1, false, "ERROR x", null).Encode(new WireWriter(4))));

        Assert.False(decoded.Succeeded);
        Assert.Null(decoded.Binary);
    }

    [Fact]
    public async Task FrameReader_AtCleanEndOfStream_AnswersNull()
    {
        var reader = new FrameReader(new MemoryStream());

        Assert.Null(await reader.ReadAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task FrameReader_TruncatedFrame_Throws()
    {
        var frame = new AgentReply(1, true, "hello", null).Encode(new WireWriter(4));
        var reader = new FrameReader(new MemoryStream(frame.Array!, 0, frame.Count - 2));

        await Assert.ThrowsAsync<EndOfStreamException>(() => reader.ReadAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task FrameReader_OversizedHeader_IsRejected()
    {
        var reader = new FrameReader(new MemoryStream([0xFF, 0xFF, 0xFF, 0x7F]));

        await Assert.ThrowsAsync<InvalidDataException>(() => reader.ReadAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void WireReader_ReadingPastTheFrame_Throws()
    {
        Assert.Throws<InvalidDataException>(static () =>
        {
            var reader = new WireReader(new ArraySegment<byte>([1, 2]));

            reader.ReadUInt32();
        });
    }

    [Fact]
    public void PipeName_IsDerivedFromThePid() => Assert.Equal("wpf-agent-inspector-1234", ProtocolInfo.PipeName(1234));

    private static async Task<ArraySegment<byte>> FrameOfAsync(ArraySegment<byte> frame)
    {
        var reader = new FrameReader(new MemoryStream(frame.Array!, frame.Offset, frame.Count));

        return await reader.ReadAsync(TestContext.Current.CancellationToken) ?? throw new InvalidDataException("no frame");
    }
}
