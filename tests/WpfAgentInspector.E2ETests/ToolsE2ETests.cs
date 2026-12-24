using System.Text.RegularExpressions;
using ModelContextProtocol.Protocol;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed partial class ToolsE2ETests(AppsFixture apps)
{
    [Fact]
    public async Task GetTree_ShowsTheSampleWindow()
    {
        var tree = await apps.Net11Async("get_tree", Args.Of(("element", "#Root"), ("depth", 3)));

        Assert.Matches(@"^\d+ nodes\ne\d+ MainWindow #Root", tree);
        Assert.Matches(@"TextBox #NameBox @NameInput", tree);
        Assert.Matches(@"Button #DisabledButton ""Disabled"" \d+x\d+ disabled", tree);
    }

    [Fact]
    public async Task GetTree_AutomationTree_ShowsPatterns()
    {
        var tree = await apps.Net11Async("get_tree", Args.Of(("element", "#ButtonRow"), ("tree", "automation")));

        Assert.Contains("Button #SaveButton Button \"Save\"", tree, StringComparison.Ordinal);
        Assert.Contains("[Invoke]", tree, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WaitFor_AMisspeltConditionArgument_IsRefusedInsteadOfAnsweringSatisfied()
    {
        var answer = await apps.Net11Async("wait_for", Args.Of(("element", "#SaveButton"), ("property", "IsEnabled"), ("value", "False")));

        Assert.StartsWith("ERROR InvalidArgument: wait_for takes no argument 'value'", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FindElements_FindsByBaseType()
    {
        var found = await apps.Net11Async("find_elements", Args.Of(("type", "ButtonBase"), ("root", "#ButtonRow")));

        Assert.StartsWith("3 elements", found, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ElementAt_TheScreenPointOfTheSaveButton_AnswersIt()
    {
        var layout = await apps.Net11Async("get_layout", Args.Of(("element", "#SaveButton")));
        var point = OnScreen().Match(layout);
        var hit = await apps.Net11Async("element_at", Args.Of(("x", double.Parse(point.Groups[1].Value, CultureInfo.InvariantCulture) + 4), ("y", double.Parse(point.Groups[2].Value, CultureInfo.InvariantCulture) + 4)));

        Assert.True(point.Success, layout);
        Assert.Contains("Button #SaveButton", hit, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetFocus_AnswersAFocusReport()
    {
        var focus = await apps.Net11Async("get_focus", Args.Of());

        Assert.Matches("keyboard: |logical focus in |active window: |no element has focus|mouse over: ", focus);
    }

    [Fact]
    public async Task GetProperties_ShowsTheBoundText()
    {
        var properties = await apps.Net11Async("get_properties", Args.Of(("element", "#Greeting")));

        Assert.Contains("+Binding(Greeting Active)", properties, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetProperty_DelvesIntoTheViewModel()
    {
        var items = await apps.Net11Async("get_property", Args.Of(("name", "DataContext.Items[2]")));

        Assert.Contains("value: \"Gamma\"", items, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetProperty_Explain_NamesTheMissingSegmentAndTheViewModelType()
    {
        var explained = await apps.Net11Async("get_property", Args.Of(("element", "#BrokenBinding"), ("name", "Text"), ("explain", true)));

        Assert.Matches(@"  source: MainViewModel \(DataContext of e\d+ TextBlock #BrokenBinding\)\n", explained);
        Assert.Contains("  .DoesNotExist - MainViewModel has no property 'DoesNotExist'", explained, StringComparison.Ordinal);
        Assert.Contains("  <- stops here\n  target: .Text = \"\"", explained, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SetProperty_ChangesTheLiveValue()
    {
        var set = await apps.Net11Async("set_property", Args.Of(("element", "#ClickCount"), ("name", "FontSize"), ("value", "20")));
        var cleared = await apps.Net11Async("set_property", Args.Of(("element", "#ClickCount"), ("name", "FontSize"), ("clear", true)));

        Assert.Contains("FontSize = 20  Local", set, StringComparison.Ordinal);
        Assert.Contains("FontSize = 12  Default", cleared, StringComparison.Ordinal);
    }

    [Fact]
    public async Task BindingErrors_FindTheBrokenBindingFromStartup()
    {
        var errors = await apps.Net11Async("binding_errors", Args.Of(("max", 5)));
        var verbose = await apps.Net11Async("binding_errors", Args.Of(("verbose", true)));

        Assert.Contains("TextBlock #BrokenBinding .Text  +Binding(DoesNotExist PathError)", errors, StringComparison.Ordinal);
        Assert.Matches(@"^[^\n]* - not listed: [1-9]\d* traced for a live binding", errors);
        Assert.DoesNotContain("BindingExpression:Path=DoesNotExist;", errors, StringComparison.Ordinal);
        Assert.Contains("trace: System.Windows.Data Error: 40", verbose, StringComparison.Ordinal);
        Assert.Contains("BindingExpression:Path=DoesNotExist;", verbose, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetResources_ResolvesAnApplicationResource()
    {
        var resource = await apps.Net11Async("get_resources", Args.Of(("key", "AppTitle")));
        var chain = await apps.Net11Async("get_resources", Args.Of(("element", "#SaveButton")));

        Assert.Contains("key AppTitle = \"WpfAgentInspector Sample\"", resource, StringComparison.Ordinal);
        Assert.Contains("defined in: Application", resource, StringComparison.Ordinal);
        Assert.Contains("AccentBrush = #FF0078D4  (SolidColorBrush)", chain, StringComparison.Ordinal);
        Assert.Contains("Application (2 keys)", chain, StringComparison.Ordinal);
    }

    [Fact]
    public async Task GetStyles_EvaluatesTheDataTrigger()
    {
        var styles = await apps.Net11Async("get_styles", Args.Of(("element", "#SaveButton")));

        Assert.Contains("style: key=PrimaryButton", styles, StringComparison.Ordinal);
        Assert.Matches(@"data-trigger \{Binding IsDirty\}=""True""  (ACTIVE|inactive) -> FontWeight=Bold", styles);
    }

    [Fact]
    public async Task ListMethodsAndInvokeMethod_ReachTheViewModel()
    {
        var methods = await apps.Net11Async("list_methods", Args.Of(("path", "DataContext")));
        var invoked = await apps.Net11Async("invoke_method", Args.Of(("path", "DataContext"), ("method", "Describe"), ("args", new[] { "agents", "2" })));

        Assert.Contains("Reset() : Void", methods, StringComparison.Ordinal);
        Assert.Contains("command SaveCommand", methods, StringComparison.Ordinal);
        Assert.Equal("invoked MainViewModel.Describe -> \"agents:2\"", invoked);
    }

    [Fact]
    public async Task InteractAndTraceEvents_ClickTheSaveButtonAndRecordIt()
    {
        await apps.Net11Async("trace_events", Args.Of(("action", "start"), ("events", "Click")));

        var clicked = await apps.Net11Async("interact", Args.Of(("element", "#SaveButton")));
        var events = await apps.Net11Async("trace_events", Args.Of(("action", "read")));
        var status = await apps.Net11Async("wait_for", Args.Of(("element", "#StatusText"), ("property", "Text"), ("equals", "Saved Alice")));

        await apps.Net11Async("trace_events", Args.Of(("action", "stop")));
        await apps.Net11Async("invoke_method", Args.Of(("path", "DataContext"), ("method", "Reset")));

        Assert.StartsWith("invoke e", clicked, StringComparison.Ordinal);
        Assert.Contains("ButtonBase.Click  src=", events, StringComparison.Ordinal);
        Assert.StartsWith("satisfied after ", status, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SendInputAndSetFocus_TypeIntoTheNameBox()
    {
        await apps.Net11Async("set_property", Args.Of(("element", "#NameBox"), ("name", "Text"), ("value", "Dana")));

        var focused = await apps.Net11Async("set_focus", Args.Of(("element", "#NameBox")));
        var typed = await apps.Net11Async("send_input", Args.Of(("element", "#NameBox"), ("text", "!")));
        var greeting = await apps.Net11Async("wait_for", Args.Of(("element", "#Greeting"), ("property", "Text"), ("equals", "Hello, Dana!")));

        await apps.Net11Async("invoke_method", Args.Of(("path", "DataContext"), ("method", "Reset")));

        Assert.StartsWith("focus: ", focused, StringComparison.Ordinal);
        Assert.StartsWith("typed 1 chars (wpf)", typed, StringComparison.Ordinal);
        Assert.StartsWith("satisfied after ", greeting, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Screenshot_ReturnsAPngImageBlock()
    {
        var result = await apps.Server.CallRawAsync("screenshot", Args.Of(("app", apps.Net11.ToString(CultureInfo.InvariantCulture)), ("element", "#SaveButton")), TestContext.Current.CancellationToken);
        var image = Assert.Single(result.Content.OfType<ImageContentBlock>());

        Assert.Equal("image/png", image.MimeType);
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], image.DecodedData.Span[..4].ToArray());
        Assert.Contains("Button #SaveButton", Assert.Single(result.Content.OfType<TextContentBlock>()).Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Screenshot_WithPath_SavesTheFileInsteadOfReturningIt()
    {
        var path = Path.Combine(Repository.IsolatedDirectory("shot"), "window.png");
        var answer = await apps.Net11Async("screenshot", Args.Of(("path", path), ("maxSize", 400)));

        Assert.Contains("saved " + path, answer, StringComparison.Ordinal);
        Assert.True(new FileInfo(path).Length > 1000);
    }

    [Fact]
    public async Task HighlightLayoutAndXaml_DescribeTheElement()
    {
        var highlighted = await apps.Net11Async("highlight", Args.Of(("element", "#SaveButton"), ("seconds", 1)));
        var layout = await apps.Net11Async("get_layout", Args.Of(("element", "#SaveButton")));
        var xaml = await apps.Net11Async("get_xaml", Args.Of(("element", "#AgreeBox")));

        Assert.StartsWith("highlighting e", highlighted, StringComparison.Ordinal);
        Assert.Contains("padding=12,4,12,4", layout, StringComparison.Ordinal);
        Assert.Contains("<CheckBox", xaml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TraceLog_HoldsTheStartupBindingError()
    {
        var log = await apps.Net11Async("trace_log", Args.Of(("filter", "DoesNotExist"), ("unique", true)));

        Assert.Matches(@"^[1-9]\d* trace lines", log);
        Assert.Contains("BindingExpression path error: 'DoesNotExist'", log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WaitFor_TimesOutWithTheLastState()
    {
        var answer = await apps.Net11Async("wait_for", Args.Of(("element", "#StatusText"), ("property", "Text"), ("equals", "never"), ("timeoutMs", 300)));

        Assert.StartsWith("ERROR OperationFailed: timed out", answer, StringComparison.Ordinal);
    }

    [GeneratedRegex(@"on screen: \((-?\d+),(-?\d+)\) px")]
    private static partial Regex OnScreen();
}
