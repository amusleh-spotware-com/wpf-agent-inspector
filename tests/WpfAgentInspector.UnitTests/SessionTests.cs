using System.IO;
using WpfAgentInspector.Server.Sessions;

namespace WpfAgentInspector.UnitTests;

public sealed class SessionTests
{
    [Theory]
    [InlineData("8.0.11", "net8.0-windows")]
    [InlineData("10.0.1", "net8.0-windows")]
    [InlineData("11.0.0", "net11.0-windows")]
    [InlineData("12.0.0-preview.1", "net11.0-windows")]
    public void FrameworkForCore_PicksTheNewestAgentTheRuntimeCanLoad(string version, string expected) =>
        Assert.Equal(expected, AgentFiles.FrameworkForCore(version));

    [Fact]
    public void FrameworkForCore_OlderThanNet8_IsRefused()
    {
        var error = Assert.Throws<WpfAgentInspector.Server.ServerException>(static () => AgentFiles.FrameworkForCore("6.0.36"));

        Assert.Equal("AttachFailed", error.Code);
    }

    [Fact]
    public void RuntimeConfig_PinsTheExactLoadedFramework()
    {
        var json = System.Text.Json.JsonElement.Parse(RuntimeConfig.Render("10.0.11")).GetProperty("runtimeOptions");

        Assert.Equal("net10.0", json.GetProperty("tfm").GetString());
        Assert.Equal("10.0.11", json.GetProperty("framework").GetProperty("version").GetString());
        Assert.Equal("Microsoft.NETCore.App", json.GetProperty("framework").GetProperty("name").GetString());
    }

    [Fact]
    public async Task CoreVersion_ReadsTheFrameworkOfAnAppHost()
    {
        var directory = Directory.CreateTempSubdirectory("wpf-agent-inspector-launch-").FullName;
        var exe = Path.Combine(directory, "App.exe");

        await File.WriteAllTextAsync(Path.Combine(directory, "App.runtimeconfig.json"), """{"runtimeOptions":{"tfm":"net10.0","frameworks":[{"name":"Microsoft.NETCore.App","version":"10.0.0"},{"name":"Microsoft.WindowsDesktop.App","version":"10.0.0"}]}}""", TestContext.Current.CancellationToken);

        Assert.Equal("10.0.0", await Launcher.CoreVersionAsync(exe, TestContext.Current.CancellationToken));
        Assert.Null(await Launcher.CoreVersionAsync(Path.Combine(directory, "Framework.exe"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task AgentFiles_StagesTheAgentByContentHash()
    {
        var cache = Directory.CreateTempSubdirectory("wpf-agent-inspector-cache-").FullName;
        var files = new AgentFiles(AppContext.BaseDirectory, cache);

        var first = await files.AgentAsync("net11.0-windows", TestContext.Current.CancellationToken);
        var second = await files.AgentAsync("net11.0-windows", TestContext.Current.CancellationToken);

        Assert.Equal(first, second);
        Assert.StartsWith(cache, first, StringComparison.OrdinalIgnoreCase);
        Assert.True(File.Exists(first));
    }

    [Theory]
    [InlineData((ushort)0x014C, (ushort)0x8664, (ushort)0, "X86")]
    [InlineData((ushort)0, (ushort)0x8664, (ushort)0, "X64")]
    [InlineData((ushort)0, (ushort)0xAA64, (ushort)0, "Arm64")]
    [InlineData((ushort)0, (ushort)0xAA64, (ushort)0x8664, "X64")]
    [InlineData((ushort)0x014C, (ushort)0xAA64, (ushort)0x014C, "X86")]
    public void ProcessMachine_PrefersTheReportedMachineOverTheNativeOne(ushort processMachine, ushort nativeMachine, ushort reported, string expected) =>
        Assert.Equal(expected, ProcessMachine.Map(processMachine, nativeMachine, reported).ToString());

    [Theory]
    [InlineData(0xC1230000u, "X64", false)]
    [InlineData(0x7FFB0000u, "X64", false)]
    [InlineData(0u, "X64", true)]
    [InlineData(0x6F2A0000u, "X86", false)]
    [InlineData(0xC0000005u, "X86", true)]
    public void LoadFailed_ReadsTheTruncatedX64HandleAsSuccess(uint exitCode, string architecture, bool failed) =>
        Assert.Equal(failed, Injector.LoadFailed(exitCode, Enum.Parse<TargetArchitecture>(architecture)));

    [Fact]
    public void CoreVersion_ReadsTheSharedFrameworkFolder() =>
        Assert.Equal("10.0.11", CoreRuntime.Version(@"C:\Program Files\dotnet\shared\Microsoft.NETCore.App\10.0.11\coreclr.dll"));

    [Fact]
    public void ImagePath_ForA32BitTarget_ReadsTheSysWow64CopyOfASystem32Module()
    {
        var system32 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "kernel32.dll");
        var wow64 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.SystemX86), "kernel32.dll");

        Assert.Equal(wow64, Injector.ImagePath(system32, TargetArchitecture.X86), ignoreCase: true);
        Assert.Equal(system32, Injector.ImagePath(system32, TargetArchitecture.X64));
        Assert.Equal(@"C:\apps\boot.dll", Injector.ImagePath(@"C:\apps\boot.dll", TargetArchitecture.X86));
    }

    [Fact]
    public void BootRequest_RoundTripsThroughItsWireText()
    {
        var request = new WpfAgentInspector.Boot.BootRequest("core", @"C:\a\agent.dll", @"C:\a\x.json", "T, A", "StartNative", "injected", @"C:\log.txt");

        Assert.Equal(request, WpfAgentInspector.Boot.BootRequest.Parse(request.Render()));
        Assert.Null(WpfAgentInspector.Boot.BootRequest.Parse("too\nfew"));
        Assert.True(WpfAgentInspector.Boot.BootCodes.IsFailure(WpfAgentInspector.Boot.BootCodes.NoHostFxr));
        Assert.False(WpfAgentInspector.Boot.BootCodes.IsFailure(0));
    }

    [Fact]
    public void Refusal_OfAProcessWhoseModulesCannotBeRead_BlamesTheIntegrityLevelNotWpf()
    {
        var unreadable = new TargetProcess(4242, "cTrader", string.Empty, RuntimeKind.Unknown, string.Empty, TargetArchitecture.X64, []);

        var refusal = SessionRegistry.Refusal(unreadable, alive: true);

        Assert.Equal("AttachFailed", refusal.Code);
        Assert.Contains("higher integrity", refusal.Render(), StringComparison.Ordinal);
        Assert.Contains("--run-level highest", refusal.Render(), StringComparison.Ordinal);
    }

    [Fact]
    public void Refusal_OfAReadableProcessWithoutWpf_IsNotWpf()
    {
        var console = new TargetProcess(4243, "tool", string.Empty, RuntimeKind.Core, "11.0.0", TargetArchitecture.X64, [new WpfAgentInspector.Server.Native.ModuleInfo(@"C:\Windows\System32\ntdll.dll", 1)]);

        Assert.Equal("NotWpf", SessionRegistry.Refusal(console, alive: true).Code);
        Assert.Contains("exited while", SessionRegistry.Refusal(console with { Modules = [] }, alive: false).Render(), StringComparison.Ordinal);
    }
}
