namespace WpfAgentInspector.Protocol;

internal sealed record AgentRequest(uint Id, string Command, IReadOnlyList<KeyValuePair<string, string>> Arguments)
{
    public ArraySegment<byte> Encode(WireWriter writer)
    {
        writer.WriteUInt32(Id);
        writer.WriteString(Command);
        writer.WriteVarInt(Arguments.Count);

        foreach (var argument in Arguments)
        {
            writer.WriteString(argument.Key);
            writer.WriteString(argument.Value);
        }

        return writer.Frame();
    }

    public static AgentRequest Decode(ArraySegment<byte> frame)
    {
        var reader = new WireReader(frame);
        var id = reader.ReadUInt32();
        var command = reader.ReadString();
        var count = reader.ReadVarInt();
        var arguments = new KeyValuePair<string, string>[count];

        for (var index = 0; index < count; index++)
            arguments[index] = new KeyValuePair<string, string>(reader.ReadString(), reader.ReadString());

        return new AgentRequest(id, command, arguments);
    }
}
