namespace WpfLens.Protocol;

internal ref struct WireReader
{
    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

    private readonly byte[] buffer;
    private readonly int end;
    private int position;

    public WireReader(ArraySegment<byte> frame)
    {
        buffer = frame.Array ?? [];
        position = frame.Offset;
        end = frame.Offset + frame.Count;
    }

    public byte ReadByte()
    {
        Require(1);

        return buffer[position++];
    }

    public uint ReadUInt32()
    {
        Require(sizeof(uint));

        var value = (uint)(buffer[position] | buffer[position + 1] << 8 | buffer[position + 2] << 16 | buffer[position + 3] << 24);

        position += sizeof(uint);

        return value;
    }

    public int ReadVarInt()
    {
        var value = 0u;

        for (var shift = 0; shift < 35; shift += 7)
        {
            var next = ReadByte();

            value |= (uint)(next & 0x7F) << shift;

            if (next < 0x80)
                return (int)value;
        }

        throw new InvalidDataException("a variable-length integer ran past five bytes");
    }

    public string ReadString()
    {
        var count = ReadVarInt();

        Require(count);

        var text = Utf8.GetString(buffer, position, count);

        position += count;

        return text;
    }

    public byte[]? ReadBytes()
    {
        var count = ReadVarInt();

        if (count is 0)
            return null;

        Require(count);

        var data = new byte[count];

        Buffer.BlockCopy(buffer, position, data, 0, count);
        position += count;

        return data;
    }

    private readonly void Require(int count)
    {
        if (count < 0 || position + count > end)
            throw new InvalidDataException("a frame ended before its declared content");
    }
}
