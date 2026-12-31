using System.IO;
using WpfAgentInspector.Server;
using WpfAgentInspector.Server.Sessions;
using WpfAgentInspector.Server.Tools;

namespace WpfAgentInspector.UnitTests;

public sealed class LaunchOptionsTests
{
    [Fact]
    public void Parse_KeepsEverythingAfterTheFirstEqualsSign_AndTheLastEntryOfAName()
    {
        var variables = LaunchEnvironment.Parse(["FLAG=1", "QUERY=a=b", "flag=2", "GONE="]);

        Assert.Equal([new LaunchVariable("flag", "2"), new LaunchVariable("QUERY", "a=b"), new LaunchVariable("GONE", string.Empty)], variables);
        Assert.Empty(LaunchEnvironment.Parse(null));
    }

    [Theory]
    [InlineData("hunter2", "env entry 2 has no '='")]
    [InlineData("=hunter2", "env entry 2 has no name before '='")]
    [InlineData(" =hunter2", "env entry 2 has no name before '='")]
    public void Parse_AnEntryWithoutAName_IsRefusedWithoutEchoingIt(string entry, string message)
    {
        var error = Assert.Throws<ServerException>(() => LaunchEnvironment.Parse(["OK=1", entry]));

        Assert.Equal("InvalidArgument", error.Code);
        Assert.Equal(message, error.Message);
        Assert.Contains("env=[\"MY_FLAG=1\"]", error.Remedy, StringComparison.Ordinal);
        Assert.DoesNotContain("hunter2", error.Render(), StringComparison.Ordinal);
    }

    [Fact]
    public void Apply_SetsAndRemoves_AndTheAgentHookIsAppendedToTheCallersHook()
    {
        var environment = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase) { ["KEPT"] = "k", ["GONE"] = "g", ["DOTNET_STARTUP_HOOKS"] = "inherited.dll" };

        LaunchEnvironment.Apply(environment, LaunchEnvironment.Parse(["GONE=", "dotnet_startup_hooks=mine.dll", "NEW=n"]));
        LaunchEnvironment.AddHook(environment, "agent.dll");

        Assert.Equal("k", environment["KEPT"]);
        Assert.Equal("n", environment["NEW"]);
        Assert.DoesNotContain("GONE", environment.Keys);
        Assert.Equal("mine.dll" + Path.PathSeparator + "agent.dll", environment["DOTNET_STARTUP_HOOKS"]);
    }

    [Fact]
    public void AddHook_WithTheInheritedHookRemoved_LeavesOnlyTheAgent()
    {
        var environment = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase) { ["DOTNET_STARTUP_HOOKS"] = "inherited.dll" };

        LaunchEnvironment.Apply(environment, LaunchEnvironment.Parse(["DOTNET_STARTUP_HOOKS="]));
        LaunchEnvironment.AddHook(environment, "agent.dll");

        Assert.Equal("agent.dll", environment["DOTNET_STARTUP_HOOKS"]);
    }

    [Fact]
    public void Describe_NamesTheVariablesAndNeverTheirValues()
    {
        Assert.Equal("\nenv: TOKEN set, GONE removed", LaunchEnvironment.Describe(LaunchEnvironment.Parse(["TOKEN=hunter2", "GONE="])));
        Assert.Equal(string.Empty, LaunchEnvironment.Describe([]));
    }

    [Theory]
    [InlineData(900, 300, "launched\ntimeoutSeconds=900 capped at 300")]
    [InlineData(1, 5, "launched\ntimeoutSeconds=1 raised to 5")]
    [InlineData(300, 300, "launched")]
    [InlineData(5, 5, "launched")]
    public void LaunchTimeout_OutsideItsRange_IsLimitedAndNoted(int asked, int usedSeconds, string answer)
    {
        var timeout = new LaunchTimeout(asked);

        Assert.Equal(TimeSpan.FromSeconds(usedSeconds), timeout.Value);
        Assert.Equal(answer, timeout.Noted("launched"));
    }

    [Fact]
    public async Task LaunchTimeout_NotesAnErrorOnce() =>
        Assert.Equal("ERROR LaunchFailed: no\nremedy: yes\ntimeoutSeconds=900 capped at 300", await new LaunchTimeout(900).RunAsync(static () => throw new ServerException("LaunchFailed", "no", "yes")));

    [Fact]
    public void LaunchWait_ReadsTheCodeTheMessageAndTheLastStateOfAnAgentAnswer()
    {
        const string TimedOut = "ERROR OperationFailed: timed out after 1003 ms waiting for #Save.IsVisible == True - last state: not found\nremedy: raise timeoutMs=";
        const string Busy = "ERROR UiThreadBusy: the UI thread did not answer\nremedy: retry";

        Assert.Equal("OperationFailed", LaunchWait.CodeOf(TimedOut));
        Assert.Equal("not found", LaunchWait.StateOf(TimedOut));
        Assert.Equal("the UI thread did not answer", LaunchWait.StateOf(Busy));
        Assert.Equal("e5 Button #SaveButton", LaunchWait.ElementOf("satisfied after 12 ms: e5 Button #SaveButton .IsVisible = True"));
    }
}
