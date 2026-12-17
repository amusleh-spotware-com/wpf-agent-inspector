using System.IO;
using WpfAgentInspector.Server.Native;

namespace WpfAgentInspector.UnitTests;

public sealed class PeExportsTests
{
    private static readonly string System32 = Environment.GetFolderPath(Environment.SpecialFolder.System);
    private static readonly string SysWow64 = Environment.GetFolderPath(Environment.SpecialFolder.SystemX86);

    [Fact]
    public async Task Find_LoadLibraryWInTheNativeKernel32_AnswersAnRva()
    {
        var image = await File.ReadAllBytesAsync(Path.Combine(System32, "kernel32.dll"), TestContext.Current.CancellationToken);

        Assert.True(PeExports.Find(image, "LoadLibraryW") > 0);
        Assert.Equal(0x8664, PeExports.Machine(image));
    }

    [Fact]
    public async Task Find_LoadLibraryWInThe32BitKernel32_ParsesPe32()
    {
        var image = await File.ReadAllBytesAsync(Path.Combine(SysWow64, "kernel32.dll"), TestContext.Current.CancellationToken);

        Assert.True(PeExports.Find(image, "LoadLibraryW") > 0);
        Assert.Equal(0x014C, PeExports.Machine(image));
    }

    [Fact]
    public async Task Find_TheBootstrapExport_InThePackagedBootstrap()
    {
        var boot = Path.Combine(AppContext.BaseDirectory, "boot", "win-x64", "WpfAgentInspector.Boot.dll");
        var image = await File.ReadAllBytesAsync(boot, TestContext.Current.CancellationToken);

        Assert.True(PeExports.Find(image, "WpfAgentInspectorBoot") > 0);
    }

    [Fact]
    public async Task Find_AMissingExportOrAPrefixOfOne_AnswersNull()
    {
        var image = await File.ReadAllBytesAsync(Path.Combine(System32, "kernel32.dll"), TestContext.Current.CancellationToken);

        Assert.Null(PeExports.Find(image, "NoSuchExportAnywhere"));
        Assert.Null(PeExports.Find(image, "LoadLibrary"));
    }

    [Fact]
    public async Task Find_AForwardedExport_AnswersNullInsteadOfTheForwarderString()
    {
        var image = await File.ReadAllBytesAsync(Path.Combine(System32, "kernel32.dll"), TestContext.Current.CancellationToken);

        Assert.Null(PeExports.Find(image, "EnterCriticalSection"));
    }

    [Fact]
    public void Find_NotAPortableExecutable_AnswersNull()
    {
        Assert.Null(PeExports.Find("not a PE file at all, just text that is long enough to read a header"u8, "LoadLibraryW"));
        Assert.Equal(0, PeExports.Machine([]));
    }
}
