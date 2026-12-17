namespace WpfAgentInspector.Protocol;

internal sealed class WireWriter(int capacity)
{
    private const int HeaderLength = 4;
    private const int MinimumCapacity = 64;

    private static readonly UTF8Encoding Utf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

    private byte[] buffer = new byte[Math.Max(capacity, MinimumCapacity)];
    private int length = HeaderLength;

    public int Length => length - HeaderLength;

    public void WriteByte(byte value)
    {
        Reserve(1);
        buffer[length++] = value;
    }

    public void WriteUInt32(uint value)
    {
        Reserve(sizeof(uint));
        Store(buffer, length, value);
        length += sizeof(uint);
    }

    public void WriteVarInt(int value)
    {
        var remaining = (uint)value;

        Reserve(5);

        while (remaining >= 0x80)
        {
            buffer[length++] = (byte)(remaining | 0x80);
            remaining >>= 7;
        }

        buffer[length++] = (byte)remaining;
    }

    public void WriteString(string value)
    {
        var count = Utf8.GetByteCount(value);

        WriteVarInt(count);
        Reserve(count);
        length += Utf8.GetBytes(value, 0, value.Length, buffer, length);
    }

    public void WriteBytes(byte[]? data)
    {
        var count = data?.Length ?? 0;

        WriteVarInt(count);

        if (data is null || count is 0)
            return;

        Reserve(count);
        Buffer.BlockCopy(data, 0, buffer, length, count);
        length += count;
    }

    public ArraySegment<byte> Frame() => Frame(0);

    public ArraySegment<byte> Frame(int trailing)
    {
        Store(buffer, 0, (uint)(length - HeaderLength + trailing));

        return new ArraySegment<byte>(buffer, 0, length);
    }

    private static void Store(byte[] target, int offset, uint value)
    {
        target[offset] = (byte)value;
        target[offset + 1] = (byte)(value >> 8);
        target[offset + 2] = (byte)(value >> 16);
        target[offset + 3] = (byte)(value >> 24);
    }

    private void Reserve(int count)
    {
        if (length + count <= buffer.Length)
            return;

        var grown = new byte[Math.Max(buffer.Length * 2, length + count)];

        Buffer.BlockCopy(buffer, 0, grown, 0, length);
        buffer = grown;
    }
}
