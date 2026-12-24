using System.Diagnostics;
using System.IO;
using WpfAgentInspector.Server;
using WpfAgentInspector.Server.Native;
using WpfAgentInspector.Server.Sessions;

namespace WpfAgentInspector.UnitTests;

public sealed class FolderEndingTests
{
    public static TheoryData<string> TooWide =>
    [
        Path.GetPathRoot(Environment.SystemDirectory)!,
        Environment.GetFolderPath(Environment.SpecialFolder.Windows),
        Environment.SystemDirectory,
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) + @"\",
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        Path.GetDirectoryName(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile))!,
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + @"\Temp\..",
    ];

    [Theory]
    [InlineData(@"C:\app\App.exe", true)]
    [InlineData(@"c:\APP\tools\Helper.exe", true)]
    [InlineData(@"C:\app2\App.exe", false)]
    [InlineData(@"C:\app.exe", false)]
    [InlineData(@"D:\app\App.exe", false)]
    public void Contains_MatchesWholeFolderNamesOnly(string image, bool expected) =>
        Assert.Equal(expected, new FolderScope(@"C:\app", [@"C:\app"]).Contains(image));

    [Theory]
    [MemberData(nameof(TooWide))]
    public void Of_AFolderThatHoldsMoreThanOneApp_IsRefused(string folder)
    {
        var error = Assert.Throws<ServerException>(() => FolderScope.Of(folder));

        Assert.Equal("InvalidArgument", error.Code);
        Assert.Contains(" is too wide - ", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("", "is not a full path")]
    [InlineData(@"bin\Debug", "is not a full path")]
    [InlineData(@"\app", "is not a full path")]
    [InlineData(@"\\?\C:\app", "is a device path")]
    [InlineData(@"C:\no-such-folder-7f3a", "is not an existing folder")]
    public void Of_APathThatNamesNoFolder_IsRefused(string folder, string reason) =>
        Assert.Contains(reason, Assert.Throws<ServerException>(() => FolderScope.Of(folder)).Message, StringComparison.Ordinal);

    [Fact]
    public void Of_AJunction_AlsoMatchesTheFolderItPointsTo()
    {
        var parent = Path.GetFullPath(Directory.CreateTempSubdirectory("wpf-agent-inspector-scope-").FullName);
        var target = Directory.CreateDirectory(Path.Combine(parent, "target")).FullName;
        var link = Path.Combine(parent, "link");

        using (var linking = Process.Start("cmd", ["/d", "/c", "mklink", "/J", link, target]))
            Assert.True(linking.WaitForExit(10_000));

        var scope = FolderScope.Of(link + @"\");

        Assert.Equal(link, scope.Folder);
        Assert.True(scope.Contains(Path.Combine(target, "App.exe")));
        Assert.True(scope.Contains(Path.Combine(link, "App.exe")));
    }

    [Fact]
    public void ServerFamily_HoldsThisProcessAndTheParentThatStartedIt()
    {
        using var child = StartIdle();

        try
        {
            Assert.Equal(Environment.ProcessId, ProcessImage.ParentOf(child.Id));
            Assert.Equal(Environment.ProcessPath, ProcessImage.PathOf(Environment.ProcessId), ignoreCase: true);
            Assert.Contains(Environment.ProcessId, ServerFamily.Ids());
            Assert.DoesNotContain(child.Id, ServerFamily.Ids());
        }
        finally
        {
            child.Kill();
        }
    }

    [Fact]
    public async Task EndOne_EndsTheProcess_ButSkipsTheServersOwnFamily()
    {
        await using var sessions = new SessionRegistry(new AgentFiles(AppContext.BaseDirectory, Directory.CreateTempSubdirectory("wpf-agent-inspector-ending-").FullName));
        using var child = StartIdle();
        var image = RunningImage.All().Single(candidate => candidate.ProcessId == child.Id);

        var skipped = await FolderEnding.EndOneAsync(sessions, image, [child.Id], TestContext.Current.CancellationToken);
        var survived = !child.HasExited;
        var ended = await FolderEnding.EndOneAsync(sessions, image, [], TestContext.Current.CancellationToken);

        Assert.Equal("skipped " + image.Label + ": it is this WpfAgentInspector server or one of its parent processes", skipped);
        Assert.True(survived);
        Assert.Equal("ended " + image.Label, ended);
        Assert.True(child.HasExited);
    }

    [Fact]
    public void Report_NamesAnUnreadableProcess_OnlyWhenThereIsOne()
    {
        var scope = new FolderScope(@"C:\app", [@"C:\app"]);

        Assert.Equal(@"no process runs from C:\app", FolderEnding.Report(scope, [], []));
        Assert.Equal("ended 7 App\nnot checked, access denied: 8 Helper - named like an exe in that folder; end it from an elevated shell", FolderEnding.Report(scope, ["ended 7 App"], [new RunningImage(8, "Helper", null)]));
    }

    [Fact]
    public void StillRunning_NamesOnlyAProcessOfTheFolderThatStartedAfterTheLastRound()
    {
        List<RunningImage> running = [new(7, "App", @"C:\app\App.exe"), new(8, "App", @"C:\app\App.exe"), new(9, "Other", @"C:\other\Other.exe")];

        Assert.Equal(["still running 8 App: something starts it again after every kill"], FolderEnding.StillRunning(running, new FolderScope(@"C:\app", [@"C:\app"]), [7]));
    }

    private static Process StartIdle() =>
        Process.Start(new ProcessStartInfo("ping", ["-n", "60", "127.0.0.1"]) { UseShellExecute = false, CreateNoWindow = true }) ?? throw new InvalidOperationException("ping did not start");

    [Fact]
    public async Task PathOf_AnExitedProcessWhoseHandleIsStillOpen_SaysExitedInsteadOfUnreadable()
    {
        using var process = Process.Start(new ProcessStartInfo("ping", "127.0.0.1 -n 1") { UseShellExecute = false, CreateNoWindow = true }) ?? throw new InvalidOperationException("ping did not start");

        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        Assert.Equal(ProcessImage.Exited, ProcessImage.PathOf(process.Id));
    }
}
