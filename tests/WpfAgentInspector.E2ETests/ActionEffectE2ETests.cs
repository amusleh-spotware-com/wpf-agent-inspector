using System.Text.RegularExpressions;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed partial class ActionEffectE2ETests(AppsFixture apps)
{
    [Fact]
    public async Task Interact_OpenSecondWindow_NamesTheWindowOnItsOwnUiThread()
    {
        var answer = await apps.Net11Async("interact", Args.Of(("element", "#OpenSecondButton")));
        var opened = Assert.Single(Opened.Matches(answer));
        var id = opened.Groups[1].Value;

        await apps.Net11Async("invoke_method", Args.Of(("element", id), ("method", "Close")));

        var info = await apps.Net11Async("app_info", Args.Of());

        Assert.StartsWith("SecondWindow \"Second window\" 360x200", opened.Groups[2].Value, StringComparison.Ordinal);
        Assert.DoesNotContain(id + " SecondWindow", info, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Interact_ColorCombo_NamesItsDropDownWhenItOpensAndCloses()
    {
        var expanded = await apps.Net11Async("interact", Args.Of(("element", "#ColorCombo"), ("action", "expand"), ("diff", true)));
        var collapsed = await apps.Net11Async("interact", Args.Of(("element", "#ColorCombo"), ("action", "collapse")));
        var opened = Assert.Single(Opened.Matches(expanded));

        Assert.StartsWith("PopupRoot ", opened.Groups[2].Value, StringComparison.Ordinal);
        Assert.Contains("\nclosed: " + opened.Groups[1].Value + " PopupRoot ", collapsed, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Interact_Save_AnswersTheCounterItChanged_InTheFrameworkAgentToo()
    {
        var answer = await apps.CallAsync("interact", Args.Of(("app", apps.Net48.ToString(CultureInfo.InvariantCulture)), ("element", "#SaveButton")));

        Assert.Matches(@"\ntext: e\d+ TextBlock #ClickCount ""\d+"" -> ""\d+""\n", answer);
        Assert.Matches(@"\nchanged: \+\d+ -\d+ \(diff=true lists them\)$", answer);
    }

    [GeneratedRegex(@"\nopened: (e\d+) ([^\n]+)")]
    private static partial Regex Opened { get; }
}
