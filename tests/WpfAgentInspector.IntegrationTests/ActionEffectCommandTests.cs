using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed partial class ActionEffectCommandTests(WpfHost host)
{
    [Fact]
    public async Task Interact_AClickThatOpensAWindow_NamesItWithAnIdTheNextCallTakes()
    {
        Window? child = null;
        var window = await ShowAsync("OpenerWindow", () => Clicking("Opener", _ => (child = Child("EffectChild")).Show()));

        try
        {
            var answer = await host.TextAsync("interact", ("element", "#Opener"));
            var opened = Assert.Single(Opened.Matches(answer));
            var title = await host.TextAsync("get_property", ("element", opened.Groups[1].Value), ("name", "Title"));

            Assert.StartsWith("Window #EffectChild \"EffectChild title\" 220x120", opened.Groups[2].Value, StringComparison.Ordinal);
            Assert.Contains("value: \"EffectChild title\"", title, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(child, window);
        }
    }

    [Fact]
    public async Task Interact_AComboBoxDropDown_IsNamedWhenItOpensAndWhenItCloses()
    {
        var window = await ShowAsync("ComboWindow", static () => new ComboBox { Name = "EffectCombo", ItemsSource = new[] { "Red", "Green" }, SelectedIndex = 0 });

        try
        {
            var expanded = await host.TextAsync("interact", ("element", "#EffectCombo"), ("action", "expand"), ("diff", "true"));
            var collapsed = await host.TextAsync("interact", ("element", "#EffectCombo"), ("action", "collapse"));
            var opened = Assert.Single(Opened.Matches(expanded));

            Assert.StartsWith("PopupRoot ", opened.Groups[2].Value, StringComparison.Ordinal);
            Assert.Contains("\nclosed: " + opened.Groups[1].Value + " PopupRoot ", collapsed, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    [Fact]
    public async Task Interact_AClickThatClosesAFadingPopupAndChangesAText_StillNamesTheClosedPopup()
    {
        var window = await ShowAsync("PopupWindow", PopupToggle);

        try
        {
            var shown = await host.TextAsync("interact", ("element", "#PopupToggle"));
            var closed = await host.TextAsync("interact", ("element", "#PopupToggle"));
            var id = Assert.Single(Opened.Matches(shown)).Groups[1].Value;

            Assert.Contains("\nclosed: " + id + " PopupRoot ", closed, StringComparison.Ordinal);
            Assert.Contains("\"open\" -> \"shut\"", closed, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    [Fact]
    public async Task Interact_AClickThatChangesAText_AnswersTheOldAndTheNewOne()
    {
        var window = await ShowAsync("TextWindow", static () =>
        {
            var status = new TextBlock { Name = "EffectStatus", Text = "ready" };

            return new StackPanel { Children = { status, Clicking("Renamer", _ => status.Text = "done") } };
        });

        try
        {
            var answer = await host.TextAsync("interact", ("element", "#Renamer"));

            Assert.Matches(@"\nnow: e\d+ Button #Renamer [^\n]*\ntext: e\d+ TextBlock #EffectStatus ""ready"" -> ""done""\nchanged: \+1 -1 \(diff=true lists them\)$", answer);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    [Fact]
    public async Task Interact_AClickThatDoesNothing_SaysSoInOneLine_AndPatternsReportsNoChange()
    {
        var window = await ShowAsync("IdleWindow", static () => Clicking("Idle", static _ => { }));

        try
        {
            var answer = await host.TextAsync("interact", ("element", "#Idle"));
            var patterns = await host.TextAsync("interact", ("element", "#Idle"), ("action", "patterns"));

            Assert.Matches(@"^invoke e\d+ Button #Idle\nnow: [^\n]*\nchanged: nothing in windows, texts, sizes or visibility$", answer);
            Assert.DoesNotContain("changed:", patterns, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    [Fact]
    public async Task SendInput_ThatOnlyMovesTheFocusIntoATextBox_AnswersThatNothingChanged()
    {
        var window = await ShowAsync("FocusWindow", static () => new TextBox { Name = "EffectBox", Width = 100 });

        try
        {
            var answer = await host.TextAsync("send_input", ("element", "#EffectBox"), ("keys", "F5"));

            Assert.EndsWith("\nchanged: nothing in windows, texts, sizes or visibility", answer, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    [Fact]
    public async Task Interact_InAWindowAboveTheLimit_SaysThatOnlyOpeningAndClosingIsWatched()
    {
        var window = await ShowAsync("HugeWindow", static () => Many(3200, Clicking("InHuge", static _ => { })));

        try
        {
            var answer = await host.TextAsync("interact", ("element", "#InHuge"));

            Assert.Contains("\nchanged: nothing seen - a window with more than 3000 elements", answer, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    [Fact]
    public async Task Snapshot_Diff_NamesTheWindowThatOpenedSinceItWasTaken()
    {
        var window = await ShowAsync("SnapshotWindow", static () => new TextBlock { Text = "still" });
        Window? child = null;

        try
        {
            await host.TextAsync("snapshot", ("name", "roots"), ("element", "#SnapshotWindow"));
            child = await host.RunAsync(static () =>
            {
                var opened = Child("SnapshotChild");

                opened.Show();

                return opened;
            });

            var diff = await host.TextAsync("snapshot", ("name", "roots"), ("action", "diff"));

            Assert.Matches(@"^against snapshot 'roots':\nopened: e\d+ Window #SnapshotChild ""SnapshotChild title"" 220x120[^\n]*\nchanged: nothing in the window's tree$", diff);
        }
        finally
        {
            await CloseAsync(child, window);
        }
    }

    private static Button Clicking(string name, Action<Button> work)
    {
        var button = new Button { Name = name, Content = "go" };

        button.Click += (_, _) => work(button);

        return button;
    }

    private static Button PopupToggle()
    {
        var popup = new Popup { StaysOpen = true, AllowsTransparency = true, PopupAnimation = PopupAnimation.Fade, Child = new TextBlock { Text = "inside" } };
        var button = Clicking("PopupToggle", pressed =>
        {
            popup.IsOpen = !popup.IsOpen;
            pressed.Content = popup.IsOpen ? "open" : "shut";
        });

        popup.PlacementTarget = button;

        return button;
    }

    private static StackPanel Many(int count, Button button)
    {
        var panel = new StackPanel { Children = { button } };

        for (var index = 0; index < count; index++)
            panel.Children.Add(new TextBlock { Text = "row" });

        return panel;
    }

    private static Window Child(string name) =>
        new() { Name = name, Title = name + " title", Width = 220, Height = 120, ShowActivated = false };

    private Task<Window> ShowAsync(string name, Func<UIElement> content) =>
        host.RunAsync(() =>
        {
            var window = new Window { Name = name, Width = 420, Height = 220, ShowActivated = false, Content = content() };

            window.Show();
            window.UpdateLayout();

            return window;
        });

    private Task<bool> CloseAsync(params Window?[] windows) =>
        host.RunAsync(() =>
        {
            foreach (var window in windows)
                window?.Close();

            return true;
        });

    [GeneratedRegex(@"\nopened: (e\d+) ([^\n]+)")]
    private static partial Regex Opened { get; }
}
