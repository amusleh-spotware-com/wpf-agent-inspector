using WpfAgentInspector.Protocol;
using WpfAgentInspector.Server;
using WpfAgentInspector.Server.Recording;

namespace WpfAgentInspector.UnitTests;

public sealed class SuppliedTextsTests
{
    private const string Secret = "hunter2";
    private const string Withheld = " (the rest of the answer is left out: it can hold the text you passed)\nremedy: do this step by hand to see why; the steps after it did not run";

    private static readonly RecordedStep Check = new("assert", [KeyValuePair.Create("element", "#Status")], null);
    private static readonly RecordedStep Typed = LeftOut("send_input", ("element", "#Pin"), ("text", RecordedStep.Redacted));
    private static readonly RecordedStep SignIn = LeftOut("invoke_method", ("method", "SignIn"), ("args", RecordedStep.Redacted));

    [Fact]
    public void For_AMissingText_NamesEveryStepThatNeedsOne()
    {
        var refused = Assert.Throws<ServerException>(static () => SuppliedTexts.For([Check, Typed, SignIn], []));

        Assert.Equal(
            "ERROR TextNeeded: texts= must give what these steps did not record, so no step ran:\n2 send_input element=#Pin text=\"<not recorded>\"\n3 invoke_method method=SignIn args=\"<not recorded>\"\n" +
            "remedy: pass texts=[\"2=<text>\", \"3=<args>\"] with the real text after each =; repeat the number for each argument of a method",
            refused.Render());
    }

    [Theory]
    [InlineData("hunter2", "texts= entry 1 is not <step number>=<text>")]
    [InlineData("hunter2=x", "texts= entry 1 is not <step number>=<text>")]
    [InlineData("2=", "texts= entry 1 is not <step number>=<text>")]
    [InlineData(null, "texts= entry 1 is not <step number>=<text>")]
    [InlineData("1=hunter2", "step 1 takes no text from texts=, so no step ran")]
    [InlineData("9=hunter2", "step 9 takes no text from texts=, so no step ran")]
    public void For_AnEntryThatFitsNoStep_IsRefusedWithoutRepeatingIt(string? entry, string expected)
    {
        var refused = Assert.Throws<ServerException>(() => SuppliedTexts.For([Check, Typed], [entry]));

        Assert.Equal(expected, refused.Message);
        Assert.DoesNotContain(Secret, refused.Render(), StringComparison.Ordinal);
    }

    [Fact]
    public void For_TwoTextsForOneArgument_AreRefused() =>
        Assert.Equal("TextNeeded", Assert.Throws<ServerException>(static () => SuppliedTexts.For([Typed], ["1=a", "1=b"])).Code);

    [Fact]
    public void SuppliedTextErrors_OnlyForReplay_NamesTheAction() =>
        Assert.Equal("ERROR InvalidArgument: texts= belongs to action=replay\nremedy: drop texts=, or pass action=replay", SuppliedTextErrors.OnlyForReplay().Render());

    [Fact]
    public void Fill_PutsEachTextWhereOneWasLeftOut()
    {
        var both = LeftOut("send_input", ("text", RecordedStep.Redacted), ("keys", RecordedStep.Redacted));
        var texts = SuppliedTexts.For([Check, SignIn, both], ["2=alice", " 2 =a=b", "3=hunter2", "3=h,Enter"]);
        var (check, signIn, typed) = (texts.Fill(1, Check), texts.Fill(2, SignIn), texts.Fill(3, both));

        Assert.Same(Check, check);
        Assert.Equal(("alice\u001Fa=b", null), (signIn.Argument("args"), signIn.Blocker));
        Assert.Equal(("hunter2", "h,Enter"), (typed.Argument("text"), typed.Argument("keys")));
    }

    [Fact]
    public async Task FlowReplay_ATextForAnElementOfTheRecordedProcess_IsNotSent()
    {
        RecordedStep[] steps = [LeftOut("send_input", ("element", "e12"), ("text", RecordedStep.Redacted))];
        List<RecordedStep> sent = [];
        var answer = await FlowReplay.RunAsync(steps, SuppliedTexts.For(steps, ["1=hunter2"]), step =>
        {
            sent.Add(step);

            return Answer("ok");
        });

        Assert.StartsWith("FAIL step 1 of 1: send_input element=e12 text=\"<not recorded>\" - e12 has no selector that survives a restart\n", answer, StringComparison.Ordinal);
        Assert.Empty(sent);
    }

    [Theory]
    [InlineData("FAIL expected #Pin.Text == hunter2\nactual: hunter", "failed")]
    [InlineData("ERROR AmbiguousElement: 'hunter2' matches 2\nremedy: x", "ERROR AmbiguousElement")]
    public async Task FlowReplay_AStepThatFailsWithASuppliedText_SendsItAndAnswersWithoutIt(string reply, string outcome)
    {
        RecordedStep[] steps = [Check, Typed];
        List<RecordedStep> sent = [];
        var answer = await FlowReplay.RunAsync(steps, SuppliedTexts.For(steps, ["2=hunter2"]), step =>
        {
            sent.Add(step);

            return Answer(step.Tool is "assert" ? "ok" : reply);
        });

        Assert.Equal("FAIL step 2 of 2: send_input element=#Pin text=\"<not recorded>\" - " + outcome + Withheld, answer);
        Assert.Equal(Secret, sent[1].Argument("text"));
        Assert.Equal(RecordedStep.Redacted, steps[1].Argument("text"));
    }

    [Theory]
    [InlineData("hunter2", "actual: hunter2")]
    [InlineData("hunter2", "actual: HUNTER2")]
    [InlineData("pa\"ss\\word", "actual: \"pa\\\"ss\\word\"")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.a-token-that-is-longer-than-the-answer-shows", "actual: \"eyJhbGciOiJIUzI1NiJ9.a-to...\"")]
    [InlineData("first\nsecond", "actual: \"first\\nsecond\"")]
    public async Task FlowReplay_ALaterStepThatShowsTheSuppliedText_AnswersWithoutItsDetails(string text, string shown)
    {
        RecordedStep[] steps = [Typed, Check];
        var answer = await FlowReplay.RunAsync(steps, SuppliedTexts.For(steps, ["1=" + text]), step => Answer(step.Tool is "assert" ? "FAIL expected x\n" + shown : "ok"));

        Assert.Equal("FAIL step 2 of 2: assert element=#Status - failed" + Withheld, answer);
    }

    [Fact]
    public async Task FlowReplay_ALaterStepThatShowsNoSuppliedText_KeepsItsDetails()
    {
        RecordedStep[] steps = [Typed, Check];
        var answer = await FlowReplay.RunAsync(steps, SuppliedTexts.For(steps, ["1=hunter2"]), static step => Answer(step.Tool is "assert" ? "FAIL expected x\nactual: y" : "ok"));

        Assert.Equal("FAIL step 2 of 2: assert element=#Status - FAIL expected x\nactual: y", answer);
    }

    [Fact]
    public void AppRecording_Render_SaysHowAStepWithoutItsTextIsReplayed()
    {
        var recording = new Recordings().Start(7, "App", null);

        recording.Add(Typed);
        recording.Add(Check with { Blocker = "no selector" });

        Assert.Equal("recording 7 App - 2 steps\n1 send_input element=#Pin text=\"<not recorded>\" (replay needs its text in texts=)\n2 assert element=#Status (cannot replay: no selector)", recording.Render());
    }

    private static RecordedStep LeftOut(string tool, params (string Name, string Value)[] arguments) =>
        new(tool, [.. arguments.Select(static pair => KeyValuePair.Create(pair.Name, pair.Value))], StepBuilder.Unrecorded);

    private static Task<AgentReply> Answer(string text) => Task.FromResult(new AgentReply(1, !text.StartsWith("ERROR ", StringComparison.Ordinal), text, null));
}
