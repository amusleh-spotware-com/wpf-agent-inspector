using System.Buffers.Binary;

namespace WpfAgentInspector.Server.Native;

internal static class PeExports
{
    private const int SectionHeaderSize = 40;
    private const ushort Pe32Magic = 0x10B;
    private const ushort Pe32PlusMagic = 0x20B;

    public static ushort Machine(ReadOnlySpan<byte> image) =>
        Header(image) is var header and >= 0 ? BinaryPrimitives.ReadUInt16LittleEndian(image[(header + 4)..]) : (ushort)0;

    public static uint? Find(ReadOnlySpan<byte> image, ReadOnlySpan<char> name)
    {
        var header = Header(image);

        if (header < 0 || ExportDirectory(image, header) is not { } directory)
            return null;

        var start = directory.Offset;
        var names = Offset(image, header, Read32(image, start + 32));
        var ordinals = Offset(image, header, Read32(image, start + 36));
        var functions = Offset(image, header, Read32(image, start + 28));
        var count = (int)Read32(image, start + 24);

        for (var index = 0; index < count && names >= 0 && ordinals >= 0 && functions >= 0; index++)
        {
            if (NameMatches(image, Offset(image, header, Read32(image, names + index * 4)), name))
                return directory.Code(Read32(image, functions + BinaryPrimitives.ReadUInt16LittleEndian(image[(ordinals + index * 2)..]) * 4));
        }

        return null;
    }

    private static int Header(ReadOnlySpan<byte> image)
    {
        if (image.Length < 0x40 || image[0] != 'M' || image[1] != 'Z')
            return -1;

        var header = (int)Read32(image, 0x3C);

        return header > 0 && header + 24 < image.Length && image.Slice(header, 4).SequenceEqual("PE\0\0"u8) ? header : -1;
    }

    private readonly record struct Directory(int Offset, uint Rva, uint Size)
    {
        public uint? Code(uint rva) => rva >= Rva && rva < Rva + Size ? null : rva;
    }

    private static Directory? ExportDirectory(ReadOnlySpan<byte> image, int header)
    {
        var optional = header + 24;
        var directories = BinaryPrimitives.ReadUInt16LittleEndian(image[optional..]) switch
        {
            Pe32Magic => optional + 96,
            Pe32PlusMagic => optional + 112,
            _ => -1,
        };

        if (directories < 0 || directories + 8 > image.Length)
            return null;

        var rva = Read32(image, directories);
        var offset = Offset(image, header, rva);

        return offset >= 0 ? new Directory(offset, rva, Read32(image, directories + 4)) : null;
    }

    private static int Offset(ReadOnlySpan<byte> image, int header, uint rva)
    {
        var sections = BinaryPrimitives.ReadUInt16LittleEndian(image[(header + 6)..]);
        var table = header + 24 + BinaryPrimitives.ReadUInt16LittleEndian(image[(header + 20)..]);

        for (var index = 0; index < sections; index++)
        {
            var section = table + index * SectionHeaderSize;
            var virtualAddress = Read32(image, section + 12);
            var size = Math.Max(Read32(image, section + 8), Read32(image, section + 16));

            if (rva >= virtualAddress && rva < virtualAddress + size)
                return (int)(rva - virtualAddress + Read32(image, section + 20));
        }

        return -1;
    }

    private static bool NameMatches(ReadOnlySpan<byte> image, int offset, ReadOnlySpan<char> name)
    {
        if (offset < 0 || offset + name.Length >= image.Length)
            return false;

        for (var index = 0; index < name.Length; index++)
        {
            if (image[offset + index] != name[index])
                return false;
        }

        return image[offset + name.Length] is 0;
    }

    private static uint Read32(ReadOnlySpan<byte> image, int offset) =>
        offset >= 0 && offset + 4 <= image.Length ? BinaryPrimitives.ReadUInt32LittleEndian(image[offset..]) : 0;
}
