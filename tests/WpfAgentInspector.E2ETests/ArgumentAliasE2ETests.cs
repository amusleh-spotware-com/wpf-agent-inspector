namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class ArgumentAliasE2ETests(AppsFixture apps)
{
    [Fact]
    public async Task GetTree_WithRoot_AnswersThatSubtreeAndSaysHowItReadTheArgument()
    {
        var answer = await apps.Net11Async("get_tree", Args.Of(("root", "#ButtonRow")));

        Assert.Matches(@"e\d+ StackPanel #ButtonRow", answer);
        Assert.DoesNotContain("#DetailsExpander", answer, StringComparison.Ordinal);
        Assert.EndsWith("\nread root= as element=", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetTree_WithANumericPidAndALimit_BindsBoth()
    {
        var answer = await apps.CallAsync("get_tree", Args.Of(("pid", apps.Net11), ("element", "#ButtonRow"), ("limit", 50)));

        Assert.Matches(@"e\d+ Button #SaveButton", answer);
        Assert.EndsWith("\nread pid= as app=, limit= as max=", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WaitFor_WithTimeout_IsRefusedNamingTimeoutMsAndItsUnit()
    {
        var answer = await apps.Net11Async("wait_for", Args.Of(("element", "#ButtonRow"), ("timeout", 30)));

        Assert.StartsWith("ERROR InvalidArgument: wait_for takes no argument 'timeout'", answer, StringComparison.Ordinal);
        Assert.Contains("timeoutMs= is in milliseconds, e.g. timeoutMs=30000", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WaitFor_ATimeoutAboveTheMaximum_SaysTheCapItUsed()
    {
        var answer = await apps.Net11Async("wait_for", Args.Of(("element", "#ButtonRow"), ("timeoutMs", 900000)));

        Assert.StartsWith("satisfied after ", answer, StringComparison.Ordinal);
        Assert.EndsWith("\ntimeoutMs=900000 capped at 300000", answer, StringComparison.Ordinal);
    }
}
