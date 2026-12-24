using System.Windows;
using System.Windows.Controls;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class ActedOnStateTests(WpfHost host)
{
    [Fact]
    public async Task Interact_ToggleOnAPlainCheckBox_AnswersTheStateItChanged()
    {
        var answer = await ActAsync(static () => new CheckBox { Name = "Acted", Content = "plain" }, ("action", "toggle"));

        Assert.EndsWith("\nstate: toggle=Off -> toggle=On\nchanged: nothing else", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Interact_SetRangeOnAPlainSlider_AnswersTheValueItChanged()
    {
        var answer = await ActAsync(static () => new Slider { Name = "Acted", Maximum = 100, Value = 25, Width = 200 }, ("action", "set-range"), ("value", "60.5"));

        Assert.Contains("\nstate: range=25 -> range=60.5\n", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Interact_ScrollOnAScrollViewer_AnswersHowFarItMoved()
    {
        var answer = await ActAsync(static () => new ScrollViewer { Name = "Acted", Height = 100, Content = new Border { Height = 1100 } }, ("action", "scroll"), ("value", "page-down"));

        Assert.Matches(@"\nstate: scroll=0% -> scroll=[1-9][\d.]*%\n", answer);
    }

    [Fact]
    public async Task Interact_CloseThatTheAppTurnsIntoHide_SaysHiddenAndThenShown()
    {
        var isAllowed = false;
        var window = await host.ShowAsync("TrayWindow", static () => new TextBlock { Text = "tray" });
        var opener = await host.ShowAsync("TrayOpener", () => Showing(window));

        await host.RunAsync(() =>
        {
            window.Closing += (_, closing) =>
            {
                closing.Cancel = !isAllowed;

                if (closing.Cancel)
                    window.Hide();
            };

            return true;
        });

        try
        {
            var hidden = await host.TextAsync("interact", ("element", "#TrayWindow"), ("action", "close"));
            var shown = await host.TextAsync("interact", ("element", "#TrayShow"));

            Assert.Matches(@"\nhidden: e\d+ Window #TrayWindow ", hidden);
            Assert.DoesNotContain("\nclosed: ", hidden, StringComparison.Ordinal);
            Assert.Matches(@"\nshown: e\d+ Window #TrayWindow ", shown);
        }
        finally
        {
            isAllowed = true;
            await host.CloseAsync(window, opener);
        }
    }

    private static Button Showing(Window window)
    {
        var button = new Button { Name = "TrayShow", Content = "show" };

        button.Click += (_, _) => window.Show();

        return button;
    }

    private async Task<string> ActAsync(Func<FrameworkElement> content, params (string Name, string Value)[] arguments)
    {
        var window = await host.ShowAsync("ActedWindow", content);

        try
        {
            return await host.TextAsync("interact", [("element", "#Acted"), .. arguments]);
        }
        finally
        {
            await host.CloseAsync(window);
        }
    }
}
