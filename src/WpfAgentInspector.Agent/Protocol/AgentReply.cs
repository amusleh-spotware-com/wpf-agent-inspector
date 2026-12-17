namespace WpfAgentInspector.Protocol;

internal sealed record AgentReply(uint Id, bool Succeeded, string Text, byte[]? Binary)
{
    public ArraySegment<byte> Encode(WireWriter writer)
    {
        writer.WriteUInt32(Id);
        writer.WriteByte(Succeeded ? (byte)1 : (byte)0);
        writer.WriteString(Text);
        writer.WriteBytes(Binary);

        return writer.Frame();
    }

    public ArraySegment<byte> EncodeHead(WireWriter writer)
    {
        var binary = Binary?.Length ?? 0;

        writer.WriteUInt32(Id);
        writer.WriteByte(Succeeded ? (byte)1 : (byte)0);
        writer.WriteString(Text);
        writer.WriteVarInt(binary);

        return writer.Frame(binary);
    }

    public static AgentReply Decode(ArraySegment<byte> frame)
    {
        var reader = new WireReader(frame);
        var id = reader.ReadUInt32();
        var succeeded = reader.ReadByte() is 1;
        var text = reader.ReadString();

        return new AgentReply(id, succeeded, text, reader.ReadBytes());
    }
}
