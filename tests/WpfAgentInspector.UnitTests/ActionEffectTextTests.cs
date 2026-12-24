extern alias agent;

using System.Globalization;
using agent::WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.UnitTests;

public sealed class ActionEffectTextTests
{
    private static readonly object Root = new();

    [Fact]
    public void Compact_SevenRootsAndFiveTexts_StaysWithinSixLinesAndCountsTheRest()
    {
        var before = States(5, "old");
        var tree = StateDiff.Between(Captured(before), Captured(Renamed(before)), full: false);
        var lines = ChangeText.Compact(new UiChange([.. Enumerable.Range(1, 7).Select(static index => "opened: e" + index.ToString(CultureInfo.InvariantCulture))], tree, 0)).Split('\n');

        Assert.Equal(6, lines.Length);
        Assert.Equal("opened: e4", lines[3]);
        Assert.Equal("and 3 more windows or popups opened or closed (diff=true lists them)", lines[4]);
        Assert.Equal("changed: +5 -5 (diff=true lists them)", lines[5]);
    }

    [Fact]
    public void Compact_FiveChangedTexts_ShowsThreeAndCountsAll()
    {
        var before = States(5, "old");
        var lines = ChangeText.Compact(new UiChange([], StateDiff.Between(Captured(before), Captured(Renamed(before)), full: false), 0)).Split('\n');

        Assert.Equal(4, lines.Length);
        Assert.All(lines[..3], static line => Assert.Matches(@"^text: e\d+ Object ""old"" -> ""new""$", line));
        Assert.Equal("changed: +5 -5 (diff=true lists them)", lines[3]);
    }

    [Fact]
    public void Between_OnlyTheFocusMoved_IsNothingInTheCompactFormAndListedInTheFullOne()
    {
        var before = States(2, "same");
        List<ElementState> after = [before[0] with { Focused = true }, before[1]];
        var compact = StateDiff.Between(Captured(before), Captured(after), full: false);
        var full = StateDiff.Between(Captured(before), Captured(after), full: true);

        Assert.Equal("changed: nothing in windows, texts, sizes or visibility", ChangeText.Compact(new UiChange([], compact, 0)));
        Assert.Matches(@"^changed: \+1 -1\n- e\d+ Object ""same""\n\+ e\d+ Object ""same"" focused$", ChangeText.Full(new UiChange([], full, 0)));
        Assert.True(full.OnlyFocus);
    }

    [Fact]
    public void Compact_WhenSomethingWasNotCompared_NeverSaysJustNothing()
    {
        var states = States(1, "same");
        var cut = StateDiff.Between(new UiCapture([new RootCapture(Root, states, true)], 0), Captured(states), full: false);
        var whole = StateDiff.Between(Captured(states), Captured(states), full: false);

        Assert.StartsWith("changed: nothing seen - a window with more than 3000 elements", ChangeText.Compact(new UiChange([], cut, 0)), StringComparison.Ordinal);
        Assert.StartsWith("changed: nothing seen - 2 window(s) or popup(s) not compared", ChangeText.Compact(new UiChange([], whole, 2)), StringComparison.Ordinal);
        Assert.Equal("opened: e1\nchanged: nothing else", ChangeText.Compact(new UiChange(["opened: e1"], whole, 0)));
    }

    [Fact]
    public void Compact_WhenTheActedOnElementChangedItsState_LeadsWithItAndIsNotQuiet()
    {
        var states = States(1, "same");
        var change = new UiChange([.. Enumerable.Range(1, 7).Select(static index => "opened: e" + index.ToString(CultureInfo.InvariantCulture))], StateDiff.Between(Captured(states), Captured(states), full: false), 0) { State = "state: toggle=Off -> toggle=On" };
        var lines = ChangeText.Compact(change).Split('\n');

        Assert.False((change with { Roots = [] }).Quiet);
        Assert.Equal(["state: toggle=Off -> toggle=On", "opened: e1", "opened: e2", "opened: e3", "and 4 more windows or popups opened or closed (diff=true lists them)", "changed: nothing else"], lines);
    }

    [Fact]
    public void ChangesTo_AWindowThatIsOnlyHidden_IsNotCalledClosed()
    {
        var shown = Captured(States(1, "tray")).Known();
        var hidden = (new UiCapture([], 0) { Hidden = [Root] }).Known();

        Assert.StartsWith("hidden: e", Assert.Single(shown.ChangesTo(hidden)), StringComparison.Ordinal);
        Assert.StartsWith("shown: e", Assert.Single(hidden.ChangesTo(shown)), StringComparison.Ordinal);
    }

    [Fact]
    public void ChangesTo_WhenARootWasSkippedBefore_DoesNotClaimThatItOpened()
    {
        var seen = Captured(States(1, "seen")).Known();

        Assert.StartsWith("opened: e", Assert.Single(new KnownRoots([], 0).ChangesTo(seen)), StringComparison.Ordinal);
        Assert.Empty(new KnownRoots([], 1).ChangesTo(seen));
        Assert.StartsWith("closed: e", Assert.Single(seen.ChangesTo(new KnownRoots([], 0))), StringComparison.Ordinal);
        Assert.Empty(seen.ChangesTo(new KnownRoots([], 1)));
    }

    [Fact]
    public void Between_ThreeThousandNodes_StaysUnderItsBudget()
    {
        var before = States(3000, "old");
        var earlier = Captured(before);
        var later = Captured([.. before.Select(static (state, index) => index % 300 == 7 ? state with { Text = "new" } : state)]);

        StateDiff.Between(earlier, later, full: false);

        var start = GC.GetAllocatedBytesForCurrentThread();
        var diff = StateDiff.Between(earlier, later, full: false);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - start;

        Assert.Equal(10, diff.Texts.Count);
        Assert.InRange(allocated, 0, 160 * 1024);
    }

    private static List<ElementState> States(int count, string text) =>
        [.. Enumerable.Range(0, count).Select(_ => new ElementState(new object()) { Text = text })];

    private static List<ElementState> Renamed(List<ElementState> states) => [.. states.Select(static state => state with { Text = "new" })];

    private static UiCapture Captured(List<ElementState> states) => new([new RootCapture(Root, states, false)], 0);
}
