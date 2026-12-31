using System.Buffers.Binary;
using Microsoft.Win32.SafeHandles;

namespace WpfAgentInspector.Server.Native;

internal static class MappedImage
{
    private const int HeaderBytes = 0x1000;
    private const int SectionHeaderSize = 40;
    private const int LargestImage = 0x10000000;

    public static byte[] Read(SafeProcessHandle process, nint module)
    {
        var headers = new byte[HeaderBytes];

        return Copy(process, module, headers) && SizeOf(headers) is > HeaderBytes and < LargestImage and var size
            ? WithSections(process, module, headers, size)
            : [];
    }

    private static byte[] WithSections(SafeProcessHandle process, nint module, byte[] headers, int size)
    {
        var image = new byte[size];
        var header = HeaderOf(headers);
        var count = BinaryPrimitives.ReadUInt16LittleEndian(headers.AsSpan(header + 6));
        var table = header + 24 + BinaryPrimitives.ReadUInt16LittleEndian(headers.AsSpan(header + 20));

        headers.CopyTo(image, 0);

        for (var section = table; section < table + count * SectionHeaderSize && section + SectionHeaderSize <= HeaderBytes; section += SectionHeaderSize)
            CopySection(process, module, image, section);

        return image;
    }

    private static bool CopySection(SafeProcessHandle process, nint module, byte[] image, int section)
    {
        var length = BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(section + 8));
        var address = BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(section + 12));

        BinaryPrimitives.WriteInt32LittleEndian(image.AsSpan(section + 20), address);

        if (address < HeaderBytes || address >= image.Length || length <= 0)
            return false;

        var target = image.AsSpan(address, Math.Min(length, image.Length - address));
        var copied = Copy(process, module + address, target);

        if (!copied)
            target.Clear();

        return copied;
    }

    private static int SizeOf(ReadOnlySpan<byte> headers) =>
        HeaderOf(headers) is > 0 and < HeaderBytes - 256 and var header ? BinaryPrimitives.ReadInt32LittleEndian(headers[(header + 80)..]) : 0;

    private static int HeaderOf(ReadOnlySpan<byte> headers) => BinaryPrimitives.ReadInt32LittleEndian(headers[0x3C..]);

    private static unsafe bool Copy(SafeProcessHandle process, nint address, Span<byte> target)
    {
        fixed (byte* buffer = target)
            return Win32.ReadProcessMemory(process, address, buffer, (nuint)target.Length, out _);
    }
}
