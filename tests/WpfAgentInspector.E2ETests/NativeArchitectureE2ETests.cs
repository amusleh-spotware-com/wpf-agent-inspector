using System.Diagnostics;
using System.Runtime.InteropServices;

namespace WpfAgentInspector.E2ETests;

public sealed class NativeArchitectureE2ETests
{
    private static readonly TimeSpan WindowDeadline = TimeSpan.FromSeconds(60);

    private static string NativeRid { get; } = RuntimeInformation.OSArchitecture is Architecture.Arm64 ? "win-arm64" : "win-x64";

    [Fact]
    public async Task Attach_AnAppOfTheMachinesOwnArchitecture_InjectsTheMatchingBootstrapAndDrivesIt() =>
        Assert.Matches(@"\(injected the agent into \.NET 11\.\S+ " + NativeRid + @"\)", await AttachAndDriveAsync("Net11"));

    [Theory]
    [InlineData("Net48", "win-x64")]
    [InlineData("Net48X86", "win-x86")]
    public async Task Attach_AFrameworkApp_InjectsTheBootstrapOfItsOwnProcessOnX64AndArm64(string runtime, string rid) =>
        Assert.Contains("(injected the agent into .NET Framework " + rid + ")", await AttachAndDriveAsync(runtime), StringComparison.Ordinal);

    private static async Task<string> AttachAndDriveAsync(string runtime)
    {
        var token = TestContext.Current.CancellationToken;

        await using var server = await ServerProcess.StartAsync(ServerProcess.IsolatedEnvironment(), token);
        using var sample = Process.Start(new ProcessStartInfo(Repository.Sample(runtime)) { UseShellExecute = false }) ?? throw new InvalidOperationException("the sample did not start");

        try
        {
            await WaitForWindowAsync(sample, token);

            var attached = await server.CallAsync("attach", Args.Of(("app", Id(sample.Id))), token);

            Assert.StartsWith("attached ", attached, StringComparison.Ordinal);
            await AssertDrivesAsync(server, sample.Id, token);

            return attached;
        }
        finally
        {
            AppsFixture.KillQuietly(sample.Id);
        }
    }

    [Fact]
    public async Task Launch_AnAppOfTheMachinesOwnArchitecture_DrivesItThroughTheStartupHook()
    {
        var token = TestContext.Current.CancellationToken;

        await using var server = await ServerProcess.StartAsync(ServerProcess.IsolatedEnvironment(), token);
        var launched = await server.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11"))), token);
        var processId = AppsFixture.Pid(launched);

        try
        {
            Assert.Contains("(startup hook (.NET 11.", launched, StringComparison.Ordinal);
            await AssertDrivesAsync(server, processId, token);
        }
        finally
        {
            AppsFixture.KillQuietly(processId);
        }
    }

    private static async Task AssertDrivesAsync(ServerProcess server, int processId, CancellationToken token)
    {
        var app = Id(processId);
        var name = await server.CallAsync("get_property", Args.Of(("app", app), ("name", "DataContext.CustomerName")), token);
        var clicked = await server.CallAsync("interact", Args.Of(("app", app), ("element", "#SaveButton")), token);
        var status = await server.CallAsync("wait_for", Args.Of(("app", app), ("element", "#StatusText"), ("property", "Text"), ("equals", "Saved Alice")), token);

        Assert.Contains("value: \"Alice\"", name, StringComparison.Ordinal);
        Assert.StartsWith("invoke e", clicked, StringComparison.Ordinal);
        Assert.StartsWith("satisfied after ", status, StringComparison.Ordinal);
    }

    private static async Task WaitForWindowAsync(Process sample, CancellationToken token)
    {
        var clock = Stopwatch.StartNew();

        while (!sample.HasExited && sample.MainWindowHandle == 0 && clock.Elapsed < WindowDeadline)
        {
            await Task.Delay(100, token);
            sample.Refresh();
        }

        Assert.False(sample.HasExited, "the sample exited before it showed a window: a missing runtime, or a session without a desktop");
        Assert.True(sample.MainWindowHandle != 0, "the sample runs but showed no window within 60 s: a session without a desktop");
    }

    private static string Id(int processId) => processId.ToString(CultureInfo.InvariantCulture);
}
