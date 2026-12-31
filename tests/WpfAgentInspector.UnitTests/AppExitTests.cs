using WpfAgentInspector.Server.Native;
using WpfAgentInspector.Server.Sessions;

namespace WpfAgentInspector.UnitTests;

public sealed class AppExitTests
{
    private static readonly DateTimeOffset Attached = new(2026, 12, 31, 10, 0, 0, TimeSpan.Zero);

    private static readonly AppExit Exit = new("pid 42 (App)", new ProcessEnd(3, Attached.AddSeconds(4.4)), Attached, new SentCall("interact element=#Save action=click", Attached.AddSeconds(4)), string.Empty);

    [Fact]
    public void Describe_NamesTheCodeTheTimeTheLastCallAndTheOutput() =>
        Assert.Equal("pid 42 (App) exited with exit code 3, 4.4 s after the attach; this server's last call before it: interact element=#Save action=click, 0.4 s earlier; the app's last output:\nbad config", (Exit with { Output = "bad config" }).Describe(null));

    [Fact]
    public void Describe_DuringACall_SaysTheCallWasNotAnswered() =>
        Assert.Equal("pid 42 (App) exited with exit code 3, 4.4 s after the attach, before it answered wait_for element=#Done", Exit.Describe("wait_for element=#Done"));

    [Fact]
    public void Describe_ACallSentAfterTheExit_IsNotCalledTheLastOneBeforeIt() =>
        Assert.Equal("pid 42 (App) exited with exit code 3, 4.4 s after the attach", (Exit with { LastCall = new SentCall("get_tree", Attached.AddSeconds(5)) }).Describe(null));

    [Fact]
    public void Describe_WhatCouldNotBeRead_IsSaidOrLeftOut()
    {
        Assert.Equal("pid 42 (App) exited (its exit code could not be read)", (Exit with { End = new ProcessEnd(null, null) }).Describe(null));
        Assert.Equal("pid 42 (App) exited with exit code 3", (Exit with { End = new ProcessEnd(3, Attached.AddSeconds(-1)) }).Describe(null));
    }

    [Fact]
    public void SentCall_ShowsOnlyTheElementTheActionTheMethodAndTheButton()
    {
        Assert.Equal("dialogs action=click button=Yes", Described("dialogs", ("action", "click"), ("button", "Yes"), ("input", "hunter2")));
        Assert.Equal("set_property element=#Password", Described("set_property", ("element", "#Password"), ("name", "Text"), ("value", "hunter2")));
        Assert.Equal("invoke_method method=SignIn", Described("invoke_method", ("method", "SignIn"), ("args", "hunter2")));
        Assert.Equal("get_tree element=" + new string('x', 60) + "…", Described("get_tree", ("element", new string('x', 61))));
    }

    private static string Described(string tool, params (string Name, string Value)[] arguments) =>
        SentCall.Describe(tool, [.. arguments.Select(static argument => KeyValuePair.Create(argument.Name, argument.Value))]);
}
