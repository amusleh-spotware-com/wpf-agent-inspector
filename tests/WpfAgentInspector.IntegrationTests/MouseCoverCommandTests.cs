using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class MouseCoverCommandTests(WpfHost host)
{
    [Fact]
    public async Task Interact_AButtonUnderAnotherElement_ClicksItAndNamesTheCover()
    {
        var clicks = 0;
        var answer = await OnAsync(() => Under(Target(() => clicks++), Cover()), "interact");

        Assert.Equal(1, clicks);
        Assert.Matches(@"^invoke e\d+ Button #Target\ncovered by e\d+ Border #Cover at its centre - a user's click there does not reach the target\nnow: ", answer);
    }

    [Fact]
    public async Task Interact_ABadgeOnTheCentreOrADisabledCover_OnlyClaimsWhatHappensAtTheCentre()
    {
        const string Mark = @"\ncovered by e\d+ Border #Cover at its centre - a user's click there does not reach the target\nnow: ";

        Assert.Matches(Mark, await OnAsync(static () => Under(Target(static () => { }), new Border { Name = "Cover", Background = Brushes.Gray, Width = 10, Height = 10 }), "interact"));
        Assert.Matches(Mark, await OnAsync(static () => Under(Target(static () => { }), new Border { Name = "Cover", Background = Brushes.Gray, IsEnabled = false }), "interact"));
    }

    [Fact]
    public async Task Interact_AClickThatRemovesTheCover_StillNamesIt()
    {
        var cover = await host.RunAsync(Cover);
        var answer = await OnAsync(() => Under(Target(() => cover.Visibility = Visibility.Collapsed), cover), "interact");

        Assert.Equal(Visibility.Collapsed, await host.RunAsync(() => cover.Visibility));
        Assert.Matches(@"\ncovered by e\d+ Border #Cover at its centre - a user's click there does not reach the target\nnow: ", answer);
    }

    [Fact]
    public async Task Interact_ScrollIntoView_OfACoveredButton_CarriesNoMark()
    {
        var answer = await OnAsync(static () => Under(Target(static () => { }), Cover()), "interact", ("action", "scroll-into-view"));

        Assert.Matches(@"^scroll-into-view e\d+ Button #Target\nnow: ", answer);
    }

    [Theory]
    [InlineData("left", "invoke")]
    [InlineData("middle", "middle-clicked")]
    public async Task SendInput_AGestureOnACoveredButton_NamesTheCover(string click, string done)
    {
        var answer = await OnAsync(static () => Under(Target(static () => { }), Cover()), "send_input", ("click", click));

        Assert.Matches("^" + done + @" e\d+ Button #Target[^\n]* \(wpf\)\ncovered by e\d+ Border #Cover at its centre - a user's click there does not reach the target\nfocus: ", answer);
    }

    [Theory]
    [InlineData("content")]
    [InlineData("click-through")]
    [InlineData("collapsed")]
    [InlineData("beside the centre")]
    [InlineData("scrolled away")]
    [InlineData("nothing to hit")]
    [InlineData("centre past the window edge")]
    public async Task Interact_AButtonThatIsNotProvenCovered_CarriesNoMark(string scene)
    {
        var clicks = 0;
        var answer = await OnAsync(() => Scene(scene, () => clicks++), "interact");

        Assert.Equal(1, clicks);
        Assert.Matches(@"^invoke e\d+ Button #Target\nnow: ", answer);
    }

    [Fact]
    public async Task AuditUi_TwoEnabledControlsUnderOneCover_AreOneLineAndTheDisabledOneIsNotCounted()
    {
        var report = await OnAsync(static () => Under(Row(), Cover()), "audit_ui");

        Assert.Matches(@"^audit_ui: [^\n]*, 2 covered controls, [^\n]*\n", report);
        Assert.Matches(@"\ncovered controls: 2 \(a user's click at the centre does not reach the control\):\n  e\d+ Button #Target is covered by e\d+ Border #Cover x2(\n|$)", report);
    }

    [Fact]
    public async Task AuditUi_TheOverlappingPartsOfAnEditableComboBox_AreNotFindings()
    {
        var report = await OnAsync(static () => new ComboBox { IsEditable = true, Width = 120, Height = 24 }, "audit_ui");

        Assert.Contains(", 0 covered controls, ", report, StringComparison.Ordinal);
        Assert.DoesNotContain("is covered by", report, StringComparison.Ordinal);
    }

    private static Button Target(Action clicked)
    {
        var button = new Button { Name = "Target", Content = new TextBlock { Text = "Go" }, Width = 80, Height = 30 };

        button.Click += (_, _) => clicked();

        return button;
    }

    private static Button Hollow(Action clicked)
    {
        var button = new Button { Name = "Target", Template = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(Grid)) }, Width = 80, Height = 30 };

        button.Click += (_, _) => clicked();

        return button;
    }

    private static Border Cover() => new() { Name = "Cover", Background = Brushes.Gray };

    private static Grid Under(UIElement below, UIElement above) => new() { Children = { below, above } };

    private static StackPanel Row() => new()
    {
        Children = { Target(static () => { }), new Slider { Width = 80 }, new Button { Content = "off", IsEnabled = false } },
    };

    private static UIElement Scene(string scene, Action clicked) => scene switch
    {
        "click-through" => Under(Target(clicked), new Border { Background = Brushes.Gray, IsHitTestVisible = false }),
        "collapsed" => Under(Target(clicked), new Border { Background = Brushes.Gray, Visibility = Visibility.Collapsed }),
        "beside the centre" => Under(Target(clicked), new Border { Background = Brushes.Gray, Width = 180, HorizontalAlignment = HorizontalAlignment.Left }),
        "scrolled away" => ScrolledAway(Target(clicked)),
        "nothing to hit" => Under(Cover(), Hollow(clicked)),
        "centre past the window edge" => new Canvas { Children = { PastTheEdge(Target(clicked)), PastTheEdge(new Border { Background = Brushes.Gray, Width = 80, Height = 30 }) } },
        _ => Target(clicked),
    };

    private static UIElement PastTheEdge(UIElement element)
    {
        Canvas.SetLeft(element, 5000);

        return element;
    }

    private static StackPanel ScrolledAway(UIElement target)
    {
        var content = new StackPanel { Children = { new Border { Height = 60 }, target } };

        return new StackPanel { Children = { new ScrollViewer { Height = 40, Content = content }, new Border { Height = 100, Background = Brushes.Gray } } };
    }

    private async Task<string> OnAsync(Func<UIElement> content, string command, params (string Name, string Value)[] arguments)
    {
        await using var window = await TemporaryWindow.ShowAsync(host, "CoverWindow", content);

        return await host.TextAsync(command, [("element", command is "audit_ui" ? "#CoverWindow" : "#Target"), .. arguments]);
    }
}
