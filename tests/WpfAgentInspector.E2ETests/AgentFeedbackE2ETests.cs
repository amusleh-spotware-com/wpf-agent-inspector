namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class AgentFeedbackE2ETests(AppsFixture apps)
{
    [Fact]
    public async Task AuditUi_OnTheSample_FindsTheClippedLabelTheOffThemeBadgeAndTheIconButton()
    {
        var report = await apps.Net11Async("audit_ui", Args.Of(("element", "#Root")));

        Assert.Matches(@"e\d+ TextBlock #ClippedLabel .* needs \d+x\d+, has 60x\d+", report);
        Assert.Matches(@"#FFFFC107 x1: e\d+ Border\.Background Local", report);
        Assert.Matches(@"e\d+ Button #IconButton", report);
    }

    [Fact]
    public async Task AuditUi_OnTheFrameworkSample_RunsInTheNet462Agent()
    {
        var report = await apps.CallAsync("audit_ui", Args.Of(("app", apps.Net48.ToString(CultureInfo.InvariantCulture)), ("element", "#Root")));

        Assert.Matches(@"e\d+ TextBlock #ClippedLabel", report);
        Assert.Contains("#FFFFC107 x1", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetDataContext_ShowsTheMainViewModelAndTheSaveCommandState()
    {
        var report = await apps.Net11Async("get_datacontext", Args.Of(("element", "#Greeting")));

        Assert.Contains("DataContext: MainViewModel (WpfAgentInspector.Sample.MainViewModel) INotifyPropertyChanged=yes", report, StringComparison.Ordinal);
        Assert.Matches(@"set on e\d+ MainWindow #Root \(inherited\)", report);
        Assert.Matches(@"SaveCommand : ICommand = CanExecute=(True|False)", report);
    }

    [Fact]
    public async Task SetResource_AccentBrush_RepaintsTheDynamicResourceUserLive()
    {
        try
        {
            var answer = await apps.Net11Async("set_resource", Args.Of(("key", "AccentBrush"), ("value", "#FF00FF00"), ("element", "#AccentText")));
            var foreground = await apps.Net11Async("get_property", Args.Of(("element", "#AccentText"), ("name", "Foreground")));

            Assert.Matches(@"^set AccentBrush in e\d+ MainWindow #Root: #FF0078D4 -> #FF00FF00", answer);
            Assert.Contains("value: #FF00FF00", foreground, StringComparison.Ordinal);
        }
        finally
        {
            await apps.Net11Async("set_resource", Args.Of(("key", "AccentBrush"), ("value", "#FF0078D4"), ("element", "#AccentText")));
        }
    }

    [Fact]
    public async Task Interact_ExpandWithDiff_AnswersTheDetailsTextItRevealed()
    {
        try
        {
            var answer = await apps.Net11Async("interact", Args.Of(("element", "#DetailsExpander"), ("action", "expand"), ("diff", true)));

            Assert.Matches(@"changed: \+[1-9]\d* -\d+", answer);
            Assert.Matches(@"\n\+ e\d+ TextBlock #DetailsText ""Hidden details""", answer);
        }
        finally
        {
            await apps.Net11Async("interact", Args.Of(("element", "#DetailsExpander"), ("action", "collapse")));
        }
    }

    [Fact]
    public async Task FindElements_Query_FindsTheSaveButtonByAPartOfItsName()
    {
        var found = await apps.Net11Async("find_elements", Args.Of(("query", "save"), ("root", "#ButtonRow")));

        Assert.Matches(@"e\d+ Button #SaveButton", found);
    }

    [Fact]
    public async Task AnUnknownSelector_IsRefusedWithTheClosestElements()
    {
        var answer = await apps.Net11Async("get_property", Args.Of(("element", "#SaveButon"), ("name", "Content")));

        Assert.StartsWith("ERROR ElementNotFound: no element matches '#SaveButon'; closest:", answer, StringComparison.Ordinal);
        Assert.Matches(@"\ne\d+ Button #SaveButton", answer);
    }

    [Fact]
    public async Task TraceLog_AfterAClickThatThrows_ShowsTheExceptionTheAppHandled()
    {
        await apps.Net11Async("interact", Args.Of(("element", "#ThrowButton")));

        var log = await apps.Net11Async("wait_for", Args.Of(("element", "#ThrowButton"), ("timeoutMs", 500)));
        var trace = await apps.Net11Async("trace_log", Args.Of(("filter", "simulated click failure")));

        Assert.StartsWith("satisfied", log, StringComparison.Ordinal);
        Assert.Matches(@"Exception on UI thread \d+: System\.InvalidOperationException: simulated click failure \| at WpfAgentInspector\.Sample\.MainWindow\.OnThrowClicked", trace);
    }

    [Fact]
    public async Task Detach_WithClose_ClosesTheLaunchedAppGracefully()
    {
        var launched = await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11"))));
        var processId = AppsFixture.Pid(launched);

        try
        {
            var detached = await apps.CallAsync("detach", Args.Of(("app", processId.ToString(CultureInfo.InvariantCulture)), ("close", true)));

            Assert.StartsWith("detached and closed " + processId.ToString(CultureInfo.InvariantCulture), detached, StringComparison.Ordinal);
        }
        finally
        {
            AppsFixture.KillQuietly(processId);
        }
    }
}
