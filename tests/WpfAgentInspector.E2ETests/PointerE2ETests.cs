using System.Text.RegularExpressions;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed partial class PointerE2ETests(AppsFixture apps)
{
    [Fact]
    public async Task SendInput_RightClickOnTheList_OpensItsMenu_AndRemoveClosesIt()
    {
        var selected = Selected.Match(await apps.Net11Async("get_property", Args.Of(("element", "#ItemsList"), ("name", "SelectedIndex")))).Groups[1].Value;
        var answer = await apps.Net11Async("send_input", Args.Of(("element", "#ItemsList"), ("click", "right")));
        var popup = Assert.Single(Opened.Matches(answer)).Groups[1].Value;
        var chosen = await apps.Net11Async("interact", Args.Of(("element", "\"Remove\"")));

        await apps.Net11Async("set_property", Args.Of(("element", "#ItemsList"), ("name", "SelectedIndex"), ("value", selected)));

        Assert.Matches(@"^right-clicked e\d+ ListBox #ItemsList and opened the ContextMenu of e\d+ ListBox #ItemsList \(wpf\)\n", answer);
        Assert.Contains("MenuItem \"Remove\"", chosen, StringComparison.Ordinal);
        Assert.Contains("\nclosed: " + popup + " PopupRoot ", chosen, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Interact_CloseOnTheSecondWindow_AnswersAlthoughItsUiThreadEnds()
    {
        var id = Assert.Single(Opened.Matches(await apps.Net11Async("interact", Args.Of(("element", "#OpenSecondButton"))))).Groups[1].Value;
        var answer = await apps.Net11Async("interact", Args.Of(("element", id), ("action", "close")));
        var info = await apps.Net11Async("app_info", Args.Of());

        Assert.StartsWith("close " + id + " SecondWindow\nclosed: " + id + " SecondWindow ", answer, StringComparison.Ordinal);
        Assert.DoesNotContain(id + " SecondWindow", info, StringComparison.Ordinal);
    }

    [GeneratedRegex(@"\nopened: (e\d+) ")]
    private static partial Regex Opened { get; }

    [GeneratedRegex(@"\nvalue: (-?\d+)")]
    private static partial Regex Selected { get; }
}
