namespace WpfAgentInspector.Protocol;

internal sealed class FrameReader(Stream stream)
{
    public const int MaxFrame = 64 * 1024 * 1024;

    private readonly byte[] header = new byte[sizeof(uint)];
    private byte[] payload = new byte[4096];

    public async Task<ArraySegment<byte>?> ReadAsync(CancellationToken cancellationToken)
    {
        if (!await FillAsync(header, header.Length, cancellationToken).ConfigureAwait(false))
            return null;

        var size = header[0] | header[1] << 8 | header[2] << 16 | header[3] << 24;

        if (size is < 0 or > MaxFrame)
            throw new InvalidDataException("a frame declared " + size.ToString(CultureInfo.InvariantCulture) + " bytes, over the limit");

        if (payload.Length < size)
            payload = new byte[size];

        return await FillAsync(payload, size, cancellationToken).ConfigureAwait(false)
            ? new ArraySegment<byte>(payload, 0, size)
            : throw new EndOfStreamException("the pipe closed inside a frame");
    }

    private async Task<bool> FillAsync(byte[] target, int count, CancellationToken cancellationToken)
    {
        var read = 0;

        while (read < count)
        {
            var received = await ReadSomeAsync(target, read, count - read, cancellationToken).ConfigureAwait(false);

            if (received is 0)
                return read is 0 && count > 0 ? false : throw new EndOfStreamException("the pipe closed inside a frame");

            read += received;
        }

        return true;
    }

#if NET
    private ValueTask<int> ReadSomeAsync(byte[] target, int offset, int count, CancellationToken cancellationToken) =>
        stream.ReadAsync(target.AsMemory(offset, count), cancellationToken);
#else
    private Task<int> ReadSomeAsync(byte[] target, int offset, int count, CancellationToken cancellationToken) =>
        stream.ReadAsync(target, offset, count, cancellationToken);
#endif
}
