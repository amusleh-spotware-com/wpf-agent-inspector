using WpfAgentInspector.Protocol;
using WpfAgentInspector.Server;
using WpfAgentInspector.Server.Recording;

namespace WpfAgentInspector.UnitTests;

public sealed class RecordingTests
{
    private static readonly ElementTarget Password = new(true, "#Secret");

    [Fact]
    public void Build_AnElementId_BecomesTheStableSelector_AndDiffIsDropped()
    {
        var step = StepBuilder.Build(Call("interact", ("element", "e12"), ("action", "click"), ("diff", "true")), new ElementTarget(false, "#SaveButton"));

        Assert.Equal("interact element=#SaveButton action=click", step.Render());
        Assert.Null(step.Blocker);
    }

    [Fact]
    public void Build_AnElementIdWithoutAStableSelector_IsKeptAndMarked()
    {
        var step = StepBuilder.Build(Call("interact", ("element", "e12")), ElementTarget.Plain);

        Assert.Equal("interact element=e12", step.Render());
        Assert.Equal("e12 has no selector that survives a restart", step.Blocker);
    }

    [Theory]
    [InlineData("send_input", "text", "hunter2", "", "")]
    [InlineData("send_input", "keys", "h,u,Enter", "", "")]
    [InlineData("interact", "value", "hunter2", "action", "set-value")]
    [InlineData("set_property", "value", "hunter2", "name", "Password")]
    [InlineData("assert", "equals", "hunter2", "property", "DataContext.UserPassword")]
    [InlineData("invoke_method", "args", "hunter2", "method", "SetPassword")]
    [InlineData("invoke_method", "args", "alice\u001Fhunter2", "method", "SignIn")]
    [InlineData("assert", "equals", "hunter2", "element", "#PasswordText")]
    [InlineData("set_property", "value", "hunter2", "path", "DataContext.ApiToken")]
    public void Build_PasswordText_IsNeverKept(string tool, string argument, string typed, string context, string contextValue)
    {
        var step = StepBuilder.Build(Call(tool, (context, contextValue), (argument, typed)), Password);

        Assert.Equal("<not recorded>", step.Argument(argument));
        Assert.Equal("the password text was not recorded", step.Blocker);
        Assert.DoesNotContain(typed, RecordingFile.Write(new RecordedFlow("App", null, [step])), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("send_input", "text", "hunter2", "#ApiToken")]
    [InlineData("assert", "equals", "hunter2", "#PasswordText")]
    [InlineData("set_property", "value", "hunter2", "@ClientSecret")]
    public void Build_AnElementIdWhoseSelectorNamesASecret_HidesItsText(string tool, string argument, string typed, string selector) =>
        Assert.Equal("<not recorded>", StepBuilder.Build(Call(tool, ("element", "e12"), (argument, typed)), new ElementTarget(false, selector)).Argument(argument));

    [Fact]
    public void Build_AnOrdinaryCheckOrCall_KeepsItsText()
    {
        var check = StepBuilder.Build(Call("assert", ("element", "#Status"), ("property", "Text"), ("equals", "Saved")), ElementTarget.Plain);
        var call = StepBuilder.Build(Call("invoke_method", ("method", "Refresh"), ("args", "all")), ElementTarget.Plain);

        Assert.Equal(("Saved", null), (check.Argument("equals"), check.Blocker));
        Assert.Equal(("all", null), (call.Argument("args"), call.Blocker));
    }

    [Fact]
    public void Build_NavigationKeysInAPasswordBox_AreKept() =>
        Assert.Equal("Tab, Enter", StepBuilder.Build(Call("send_input", ("keys", "Tab, Enter")), Password).Argument("keys"));

    [Theory]
    [InlineData(true, "plain\n#NameBox", false, "#NameBox")]
    [InlineData(true, "plain\n@NameInput", false, "@NameInput")]
    [InlineData(true, "plain\n\"two\nlines\"", false, "\"two\nlines\"")]
    [InlineData(true, "secret\n", true, null)]
    [InlineData(false, "ERROR UnknownCommand: x\nremedy: y", true, null)]
    public void ElementTarget_Parse_TreatsAnUnknownTargetAsAPassword(bool succeeded, string text, bool secret, string? selector) =>
        Assert.Equal(new ElementTarget(secret, selector), ElementTarget.Parse(new AgentReply(1, succeeded, text, null)));

    [Fact]
    public void Records_OnlyOperatingAndCheckingCalls()
    {
        Assert.True(StepBuilder.Records(Call("interact", ("element", "#A"))));
        Assert.False(StepBuilder.Records(Call("interact", ("element", "#A"), ("action", "patterns"))));
        Assert.False(StepBuilder.Records(Call("get_tree")));
    }

    [Fact]
    public void RecordingFile_RoundTripsEveryStep_AndRefusesAnotherCommand()
    {
        var flow = new RecordedFlow("App", @"C:\App\App.exe", [Call("assert", ("element", "\"Zażółć \"x\"\""), ("equals", "a\nb")), Call("invoke_method", ("args", "1\u001F2")) with { Blocker = "why" }]);
        var read = RecordingFile.Read(RecordingFile.Write(flow));
        var refused = Assert.Throws<ServerException>(static () => RecordingFile.Read("{\"version\":1,\"steps\":[{\"tool\":\"shutdown\",\"arguments\":{}}]}"));

        Assert.Equal(flow.Executable, read.Executable);
        Assert.Equal(flow.Steps.SelectMany(static step => step.Arguments), read.Steps.SelectMany(static step => step.Arguments));
        Assert.Equal([null, "why"], read.Steps.Select(static step => step.Blocker));
        Assert.Equal("the file is not a recording: 'shutdown' is not a step record can replay", refused.Message);
    }

    [Fact]
    public async Task FlowReplay_StopsAtTheFirstFailure_AndNamesIt()
    {
        var sent = new List<string>();
        RecordedStep[] steps = [Call("interact", ("element", "#A")), Call("assert", ("element", "#B")), Call("interact", ("element", "#C"))];

        var failed = await FlowReplay.RunAsync(steps, SuppliedTexts.None, step => Answer(sent, step, step.Tool is "assert" ? "FAIL expected #B to exist" : "ok"));
        var passed = await FlowReplay.RunAsync(steps, SuppliedTexts.None, step => Answer([], step, "ok"));
        var blocked = await FlowReplay.RunAsync([steps[0] with { Blocker = "no selector" }], SuppliedTexts.None, step => Answer(sent, step, "ok"));

        Assert.Equal("FAIL step 2 of 3: assert element=#B - FAIL expected #B to exist", failed);
        Assert.Equal("PASS 3 steps", passed);
        Assert.StartsWith("FAIL step 1 of 1: interact element=#A - no selector\n", blocked, StringComparison.Ordinal);
        Assert.Equal(["#A", "#B"], sent);
    }

    [Fact]
    public void Recordings_FindByProcess_ByName_AndStopCountingAtTheLimit()
    {
        var recordings = new Recordings();
        var first = recordings.Start(1, "App", null);
        var second = recordings.Start(2, "App", null);

        for (var index = 0; index <= AppRecording.Limit; index++)
            first.Add(Call("interact", ("element", "#A")));

        second.Stop();

        Assert.Same(first, recordings.Running(1));
        Assert.Null(recordings.Running(2));
        Assert.Same(second, recordings.LatestOf("app"));
        Assert.Null(recordings.Only("App"));
        Assert.Same(second, recordings.Only("2"));
        Assert.StartsWith("recording 1 App - 500 steps, 1 more not recorded", first.Header(), StringComparison.Ordinal);
        Assert.Equal("stopped 2 App - 0 steps", second.Render());
    }

    [Fact]
    public void Recordings_WhenNothingRecords_LookupAllocatesNothing()
    {
        var recordings = new Recordings();

        recordings.Running(1);
        var before = GC.GetAllocatedBytesForCurrentThread();
        recordings.Running(1);

        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    [Theory]
    [InlineData("@Save", "cf.ByAutomationId(\"Save\")")]
    [InlineData("Button#Save", "cf.ByClassName(\"Button\").And(cf.ByAutomationId(\"Save\"))")]
    [InlineData("\"Save \"all\"\"", "cf.ByName(\"Save \\\"all\\\"\")")]
    [InlineData("Button[2]", null)]
    [InlineData("e12", null)]
    public void FlaUiSelector_Condition_TranslatesOnlyWhatUiaCanFind(string selector, string? expected) =>
        Assert.Equal(expected, FlaUiSelector.Condition(selector));

    [Theory]
    [InlineData("toggle", null, "Toggle.Pattern.Toggle()")]
    [InlineData("set-value", "a", "Value.Pattern.SetValue(\"a\")")]
    [InlineData("set-range", "12.5", "RangeValue.Pattern.SetValue(12.5)")]
    [InlineData("set-range", "1); Evil(", null)]
    [InlineData("scroll", null, "Scroll.Pattern.Scroll(ScrollAmount.NoAmount, ScrollAmount.SmallIncrement)")]
    [InlineData("unknown", null, null)]
    public void FlaUiPattern_Call_NamesTheUiaPattern(string action, string? value, string? expected) =>
        Assert.Equal(expected, FlaUiPattern.Call(action, value));

    [Fact]
    public void FlaUiCheck_Statement_WritesNothingItCannotProve()
    {
        Assert.Null(FlaUiCheck.Statement(Call("assert", ("element", "#A"), ("property", "Width"), ("equals", "200"))));
        Assert.Null(FlaUiCheck.Statement(Call("assert", ("element", "\"Saving\""), ("gone", "true"))));
        Assert.StartsWith("Check(() => Look(cf => cf.ByAutomationId(\"A\")) is { } found && !found.IsEnabled, ", FlaUiCheck.Statement(Call("assert", ("element", "#A"), ("property", "IsEnabled"), ("equals", "False"))), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("os", "right", "Find(cf => cf.ByAutomationId(\"A\")).RightClick();")]
    [InlineData("wpf", "left", "Click(Find(cf => cf.ByAutomationId(\"A\")));")]
    [InlineData("os", "triple", null)]
    [InlineData("wpf", "right", "Find(cf => cf.ByAutomationId(\"A\")).RightClick();")]
    [InlineData("wpf", "hover", null)]
    public void FlaUiStep_Statement_ClicksTheWayTheModeDid(string mode, string click, string? expected) =>
        Assert.Equal(expected, FlaUiStep.Statement(Call("send_input", ("element", "#A"), ("click", click), ("mode", mode))));

    [Theory]
    [InlineData("wheel", "-3")]
    [InlineData("dragTo", "40,0")]
    public void FlaUiStep_Statement_LeavesOutNoGestureSilently(string name, string value) =>
        Assert.Null(FlaUiStep.Statement(Call("send_input", ("element", "#A"), (name, value))));

    [Fact]
    public void StepBuilder_Build_BlocksADragToAnIdOfTheRecordedProcess() =>
        Assert.Equal("e7 names an element of the recorded process only", StepBuilder.Build(Call("send_input", ("element", "#A"), ("dragTo", "e7")), ElementTarget.Plain).Blocker);

    [Fact]
    public void FlaUiTest_Render_WritesEveryStep_AndSkipsTheOnesFlaUiCannotExpress()
    {
        RecordedStep[] steps =
        [
            Call("interact", ("element", "#Save")),
            Call("send_input", ("element", "#Name"), ("text", "a\"b")),
            Call("send_input", ("keys", "Ctrl+S")),
            Call("assert", ("element", "#Status"), ("property", "Text"), ("equals", "Saved")),
            Call("wait_for", ("element", "#Busy"), ("gone", "true"), ("timeoutMs", "9000")),
        ];
        var test = FlaUiTest.Render(FlaUiTest.ClassName("My.App"), @"C:\My\App.exe", steps);

        Assert.Contains("public sealed class MyAppRecordedTest : IDisposable", test, StringComparison.Ordinal);
        Assert.Contains("FlaUI.Core.Application.Launch(\"C:\\\\My\\\\App.exe\")", test, StringComparison.Ordinal);
        Assert.Contains("        Click(Find(cf => cf.ByAutomationId(\"Save\")));\n", test, StringComparison.Ordinal);
        Assert.Contains("        Enter(Find(cf => cf.ByAutomationId(\"Name\")), \"a\\\"b\");\n", test, StringComparison.Ordinal);
        Assert.Contains("        Assert.Skip(\"step 3 has no FlaUI equivalent (record it with mode=os: inside the app these keys only raise key events or run a key binding): send_input keys=Ctrl+S\");\n", test, StringComparison.Ordinal);
        Assert.Contains("Check(() => Look(cf => cf.ByAutomationId(\"Status\")) is { } found && Text(found) == \"Saved\", ", test, StringComparison.Ordinal);
        Assert.Contains("Check(() => Look(cf => cf.ByAutomationId(\"Busy\")) is null, \"wait_for element=#Busy gone=true timeoutMs=9000\", 9000);", test, StringComparison.Ordinal);
    }

    private static RecordedStep Call(string tool, params (string Name, string Value)[] arguments) =>
        new(tool, [.. arguments.Where(static pair => pair.Name.Length > 0).Select(static pair => KeyValuePair.Create(pair.Name, pair.Value))], null);

    private static Task<AgentReply> Answer(List<string> sent, RecordedStep step, string text)
    {
        sent.Add(step.Argument("element") ?? string.Empty);

        return Task.FromResult(new AgentReply(1, true, text, null));
    }

    [Theory]
    [InlineData("#NameBox", "@NameInput", "@NameInput")]
    [InlineData("TextBox#NameBox", "@NameInput", "@NameInput")]
    [InlineData("#NameBox", "#NameBox", "#NameBox")]
    [InlineData("#NameBox", null, "#NameBox")]
    [InlineData("\"Issue #4\"", "@Issue", "\"Issue #4\"")]
    public void Build_ANameSelector_BecomesTheAutomationIdFlaUiCanFind(string given, string? stable, string recorded) =>
        Assert.Equal(recorded, StepBuilder.Build(Call("interact", ("element", given)), new ElementTarget(false, stable)).Argument("element"));
}
