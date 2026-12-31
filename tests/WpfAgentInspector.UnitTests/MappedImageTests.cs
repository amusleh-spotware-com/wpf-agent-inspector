using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using WpfAgentInspector.Server.Native;

namespace WpfAgentInspector.UnitTests;

public sealed class MappedImageTests
{
    private const nint ThisProcess = -1;

    [Theory]
    [InlineData("LoadLibraryW")]
    [InlineData("GetProcAddress")]
    public void Read_AModuleOfARunningProcess_GivesTheExportAddressTheLoaderGives(string export)
    {
        using var process = new SafeProcessHandle(ThisProcess, ownsHandle: false);
        var kernel32 = NativeLibrary.Load("kernel32.dll");
        var expected = (uint)(NativeLibrary.GetExport(kernel32, export) - kernel32);

        Assert.Equal(expected, PeExports.Find(MappedImage.Read(process, kernel32), export));
    }

    [Fact]
    public void Read_AnAddressWithNoModule_IsEmptyAndHasNoExport()
    {
        using var process = new SafeProcessHandle(ThisProcess, ownsHandle: false);
        var image = MappedImage.Read(process, 0x10);

        Assert.Empty(image);
        Assert.Null(PeExports.Find(image, "LoadLibraryW"));
    }
}
