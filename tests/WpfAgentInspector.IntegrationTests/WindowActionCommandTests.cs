using System.Windows;
using System.Windows.Controls;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class WindowActionCommandTests(WpfHost host)
{
    [Fact]
    public async Task Interact_CloseOnAWindow_ClosesItAndNamesIt()
    {
        var window = await host.ShowAsync("CloseMe", static () => new TextBlock { Text = "bye" });
        var answer = await host.TextAsync("interact", ("element", "#CloseMe"), ("action", "close"));

        Assert.Matches(@"^close (e\d+) Window #CloseMe\nclosed: \1 Window #CloseMe ", answer);
        Assert.Null(await host.RunAsync(() => PresentationSource.FromVisual(window)));
    }

    [Fact]
    public async Task Interact_CloseThatTheAppCancels_SaysTheWindowIsStillOpen()
    {
        var isAllowed = false;
        var window = await host.ShowAsync("KeepMe", static () => new TextBlock { Text = "stay" });

        await host.RunAsync(() =>
        {
            window.Closing += (_, closing) => closing.Cancel = !isAllowed;

            return true;
        });

        var answer = await host.TextAsync("interact", ("element", "#KeepMe"), ("action", "close"));

        isAllowed = true;
        await host.CloseAsync(window);

        Assert.Matches(@"^close e\d+ Window #KeepMe\nstill open - its Closing handler cancelled the close\nchanged: nothing in windows, texts, sizes or visibility$", answer);
    }

    [Fact]
    public async Task Interact_CloseThatAsksInAModalWindow_AnswersWhileThePromptIsOpen()
    {
        Window? prompt = null;
        var window = await host.ShowAsync("AskMe", static () => new TextBlock { Text = "ask" });

        await host.RunAsync(() =>
        {
            window.Closing += (_, _) => (prompt = new Window { Name = "SavePrompt", Title = "Save?", Width = 200, Height = 100, ShowActivated = false }).ShowDialog();

            return true;
        });

        var answer = await host.TextAsync("interact", ("element", "#AskMe"), ("action", "close"));

        await host.CloseAsync(prompt);

        Assert.Contains("\nstill closing - a prompt or a slow Closing handler holds it", answer, StringComparison.Ordinal);
        Assert.Matches(@"\nopened: e\d+ Window #SavePrompt ", answer);
    }

    [Fact]
    public async Task Interact_MaximizeRestoreAndMinimize_ChangeTheWindowState()
    {
        var window = await host.ShowAsync("ResizeMe", static () => new TextBlock { Text = "size" });

        try
        {
            await host.RunAsync(() => window.ShowActivated = true);

            Assert.Contains(" state=Maximized", await host.TextAsync("interact", ("element", "#ResizeMe"), ("action", "maximize")), StringComparison.Ordinal);
            Assert.Equal(WindowState.Maximized, await host.RunAsync(() => window.WindowState));
            Assert.Contains(" state=Normal", await host.TextAsync("interact", ("element", "#ResizeMe"), ("action", "restore")), StringComparison.Ordinal);
            Assert.Contains(" state=Minimized", await host.TextAsync("interact", ("element", "#ResizeMe"), ("action", "minimize")), StringComparison.Ordinal);
            Assert.Equal(WindowState.Minimized, await host.RunAsync(() => window.WindowState));
        }
        finally
        {
            await host.CloseAsync(window);
        }
    }

    [Fact]
    public async Task Interact_CloseOnAnElement_IsRefusedNamingItsWindow_AndPatternsListsTheAbilities()
    {
        var reply = await host.SendAsync("interact", ("element", "#SaveButton"), ("action", "close"));
        var window = await host.TextAsync("interact", ("element", "#HostWindow"), ("action", "patterns"));
        var button = await host.TextAsync("interact", ("element", "#SaveButton"), ("action", "patterns"));

        Assert.False(reply.Succeeded);
        Assert.Matches(@"Button #SaveButton is not a window - it is inside (e\d+) Window #HostWindow\nremedy: interact action=close element=\1$", reply.Text);
        Assert.StartsWith("patterns: Window (close, maximize, minimize, restore)\n", window, StringComparison.Ordinal);
        Assert.StartsWith("patterns: Invoke, ScrollIntoView\n", button, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("scroll-into-view")]
    [InlineData("scrollintoview")]
    [InlineData("scroll_into_view")]
    [InlineData("ScrollIntoView")]
    public async Task Interact_ScrollIntoView_OnAPlainElement_MovesTheScrollViewer(string action)
    {
        ScrollViewer? viewer = null;
        var window = await host.ShowAsync("ScrollWindow", () => viewer = Scrolling(new TextBlock { Name = "FarBelow", Text = "far" }));

        try
        {
            var answer = await host.TextAsync("interact", ("element", "#FarBelow"), ("action", action));

            Assert.Matches(@"^scroll-into-view e\d+ TextBlock #FarBelow\n", answer);
            Assert.True(await host.RunAsync(() => viewer!.VerticalOffset) > 700, answer);
        }
        finally
        {
            await host.CloseAsync(window);
        }
    }

    [Theory]
    [InlineData("page-down")]
    [InlineData("PageDown")]
    public async Task Interact_Scroll_TakesAnySpellingOfPageDown(string value)
    {
        ScrollViewer? viewer = null;
        var window = await host.ShowAsync("PageWindow", () => viewer = Scrolling(new TextBlock { Text = "end" }));

        try
        {
            var answer = await host.TextAsync("interact", ("element", "#TallViewer"), ("action", "scroll"), ("value", value));

            Assert.True(await host.RunAsync(() => viewer!.VerticalOffset) > 0, answer);
        }
        finally
        {
            await host.CloseAsync(window);
        }
    }

    [Fact]
    public async Task Interact_SetValueWithAnUnderscore_SetsTheText()
    {
        var window = await host.ShowAsync("ValueWindow", static () => new TextBox { Name = "SpelledBox" });

        try
        {
            Assert.Contains(" value=\"abc\"", await host.TextAsync("interact", ("element", "#SpelledBox"), ("action", "set_value"), ("value", "abc")), StringComparison.Ordinal);
        }
        finally
        {
            await host.CloseAsync(window);
        }
    }

    private static ScrollViewer Scrolling(UIElement last) =>
        new() { Name = "TallViewer", Height = 100, Content = new StackPanel { Children = { new Border { Height = 900 }, last } } };
}
