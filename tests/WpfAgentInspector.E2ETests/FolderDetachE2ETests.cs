using System.Diagnostics;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class FolderDetachE2ETests(AppsFixture apps)
{
    [Fact]
    public async Task Detach_WithFolderAndKill_EndsEveryProcessOfThatFolderAndNoOther()
    {
        var exe = CopyOfTheSample();
        var folder = Path.GetDirectoryName(exe)!;
        var attached = AppsFixture.Pid(await apps.CallAsync("launch", Args.Of(("path", exe))));
        using var unattached = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false }) ?? throw new InvalidOperationException("the copied sample did not start");

        try
        {
            var ended = await apps.CallAsync("detach", Args.Of(("folder", folder), ("kill", true)));
            var again = await apps.CallAsync("detach", Args.Of(("folder", folder), ("kill", true)));

            Assert.Equal(new[] { attached, unattached.Id }.Select(Ended).Order(StringComparer.Ordinal), ended.Split('\n').Order(StringComparer.Ordinal));
            Assert.Equal("no process runs from " + folder, again);
            Assert.True(unattached.HasExited);
            Assert.All([apps.Net11, apps.Net10, apps.Net48], static processId => Assert.True(Process.TryGetProcessById(processId, out var running) && !running.HasExited));
        }
        finally
        {
            AppsFixture.KillQuietly(attached);
            AppsFixture.KillQuietly(unattached.Id);
        }
    }

    [Theory]
    [InlineData(@"C:\", "kill", "is too wide")]
    [InlineData(@"C:\Windows\System32", "kill", "is too wide")]
    [InlineData(@"bin\Debug", "kill", "is not a full path")]
    [InlineData("", "kill", "is not a full path")]
    [InlineData(@"C:\no-such-folder-7f3a", "kill", "is not an existing folder")]
    [InlineData(@"C:\no-such-folder-7f3a", "stopAgent", "takes only kill=true")]
    [InlineData(@"C:\no-such-folder-7f3a", "close", "takes only kill=true")]
    public async Task Detach_WithAFolderItMustNotEnd_IsRefused(string folder, string flag, string reason)
    {
        var answer = await apps.CallAsync("detach", Args.Of(("folder", folder), (flag, true)));

        Assert.StartsWith("ERROR InvalidArgument: ", answer, StringComparison.Ordinal);
        Assert.Contains(reason, answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Detach_WithFolderButWithoutKillOrWithApp_IsRefusedAndEndsNothing()
    {
        var folder = Path.GetDirectoryName(Repository.Sample("Net11"));
        var withoutKill = await apps.CallAsync("detach", Args.Of(("folder", folder)));
        var withApp = await apps.Net11Async("detach", Args.Of(("folder", folder), ("kill", true)));

        Assert.StartsWith("ERROR InvalidArgument: detach folder= ends processes, so it needs kill=true", withoutKill, StringComparison.Ordinal);
        Assert.StartsWith("ERROR InvalidArgument: detach folder= takes only kill=true", withApp, StringComparison.Ordinal);
        Assert.True(Process.TryGetProcessById(apps.Net11, out var running) && !running.HasExited);
    }

    private static string Ended(int processId) => "ended " + processId.ToString(CultureInfo.InvariantCulture) + " WpfAgentInspector.Sample.Net11";

    private static string CopyOfTheSample()
    {
        var source = Path.GetDirectoryName(Repository.Sample("Net11"))!;
        var target = Path.GetFullPath(Path.Combine(Repository.IsolatedDirectory("folder"), "app"));

        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var copy = Path.Combine(target, Path.GetRelativePath(source, file));

            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }

        return Path.Combine(target, "WpfAgentInspector.Sample.Net11.exe");
    }
}
