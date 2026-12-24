using System.IO;
using WpfAgentInspector.Server;
using WpfAgentInspector.Server.Remote;
using WpfAgentInspector.Server.Sessions;

namespace WpfAgentInspector.UnitTests;

public sealed class RemoteTokenTests
{
    [Fact]
    public async Task ResolveAsync_WithoutAFile_CreatesOneTokenAndReturnsTheSameOneNextTime()
    {
        var file = Path.Combine(Directory.CreateTempSubdirectory("wai-token-").FullName, "nested", "remote.token");
        var first = await RemoteToken.ResolveAsync(null, file, TestContext.Current.CancellationToken);
        var second = await RemoteToken.ResolveAsync(null, file, TestContext.Current.CancellationToken);

        Assert.Equal(43, first.Length);
        Assert.Equal(first, second);
        Assert.Equal(first, (await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken)).Trim());
        Assert.Equal("given", await RemoteToken.ResolveAsync("given", file, TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Matches_OnlyTheExactBearerHeader()
    {
        Assert.Equal("Bearer abc", RemoteToken.Header("abc"));
        Assert.True(RemoteToken.Matches("Bearer abc", "abc"));
        Assert.False(RemoteToken.Matches("Bearer abd", "abc"));
        Assert.False(RemoteToken.Matches("bearer abc", "abc"));
        Assert.False(RemoteToken.Matches(null, "abc"));
        Assert.False(RemoteToken.Matches("Bearer abcd", "abc"));
    }

    [Fact]
    public void GuestSteps_InstallOpensTheFirewallToTheLocalSubnetOnlyAndRunsTheTaskInTheConsoleSession()
    {
        var definition = GuestSteps.DefinitionFile(@"C:\t\remote.token");
        var steps = GuestSteps.Install(5590, definition).Select(GuestSteps.Render).ToList();
        var task = GuestSteps.LogonTask(5590, @"C:\t\remote.token", "highest");

        Assert.Equal(5, steps.Count);
        Assert.Contains("localport=5590 remoteip=localsubnet profile=any", steps[1], StringComparison.Ordinal);
        Assert.Equal(@"schtasks /Create /F /TN WpfAgentInspector /XML C:\t\logon-task.xml", steps[2]);
        Assert.Equal(Environment.UserDomainName + "\\" + Environment.UserName, task.User);
        Assert.EndsWith("serve --http http://0.0.0.0:5590 --token-file \"C:\\t\\remote.token\"", task.Arguments, StringComparison.Ordinal);
        Assert.Equal("\"" + task.Command + "\" " + task.Arguments, GuestSteps.ServeCommand(task));
        Assert.Null(GuestSteps.TooLong(new string('x', 261)));
        Assert.StartsWith("the logon task command is 262 characters", GuestSteps.TooLong(new string('x', 262)), StringComparison.Ordinal);
    }

    [Fact]
    public void GuestBundle_ScriptRunsTheBundledRuntimeOnTheBundledToolAndPassesArgumentsOn() =>
        Assert.Equal("@echo off\r\n\"%~dp0dotnet\\dotnet.exe\" \"%~dp0tool\\wpf-agent-inspector.dll\" guest %*\r\n", GuestBundle.ScriptText);

    [Fact]
    public void ServerErrors_AppExited_RendersCodeMessageAndRemedyAndKeepsTheLastTwentyOutputLines()
    {
        var output = new LaunchOutput();

        foreach (var line in Enumerable.Range(1, 25).Select(static index => "line " + index.ToString(System.Globalization.CultureInfo.InvariantCulture)))
            output.Add(line);

        output.Add("");
        var rendered = ServerErrors.AppExited(42, 3, output.Tail()).Render();

        Assert.StartsWith("ERROR AppExited: pid 42 exited with exit code 3 during startup; its last output:\nline 6\n", rendered, StringComparison.Ordinal);
        Assert.EndsWith("line 25\nremedy: fix the app's own startup failure - its output above, or its log file - then launch again", rendered, StringComparison.Ordinal);
        Assert.Contains("wrote nothing to stdout or stderr", ServerErrors.AppExited(1, 1, "").Render(), StringComparison.Ordinal);
    }
}
