using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class AgentFeedbackCommandTests(WpfHost host)
{
    [Fact]
    public async Task AuditUi_ReportsClippedTextOffThemeColourAndUnnamedButton_ButNotAThemeResource()
    {
        var window = await ShowAsync("AuditWindow", AuditPanel, static window => window.Resources["AuditTheme"] = new SolidColorBrush(Color.FromRgb(0x12, 0x34, 0x56)));

        try
        {
            var report = await host.TextAsync("audit_ui", ("element", "#AuditWindow"));

            Assert.Matches(@"e\d+ TextBlock #TooLong ""[^""]*"" \d+x\d+ needs \d+x\d+, has 40x\d+", report);
            Assert.Contains("#FFFFC107 x1: ", report, StringComparison.Ordinal);
            Assert.Contains("Border.Background Local", report, StringComparison.Ordinal);
            Assert.Matches(@"unnamed controls[^\n]*\n\s+e\d+ Button #IconOnly", report);
            Assert.DoesNotContain("#FF123456", report, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    [Fact]
    public async Task AuditUi_OnAPanelThatFits_ReportsNoFinding()
    {
        var window = await ShowAsync("CleanWindow", static () => new TextBlock { Name = "Short", Text = "ok" }, null);

        try
        {
            var report = await host.TextAsync("audit_ui", ("element", "#CleanWindow"));

            Assert.StartsWith("audit_ui: 0 clipped text, 0 outside the window, 0 off-theme colours (0 uses), 0 covered controls, 0 unnamed controls", report, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    [Fact]
    public async Task GetDataContext_ShowsTheViewModelItsOriginAndCommandState()
    {
        var report = await host.TextAsync("get_datacontext", ("element", "#SaveButton"));

        Assert.Contains("DataContext: SampleModel (WpfAgentInspector.IntegrationTests.SampleModel) INotifyPropertyChanged=yes", report, StringComparison.Ordinal);
        Assert.Matches(@"set on e\d+ Window #HostWindow \(inherited\)", report);
        Assert.Contains("SaveCommand : ICommand = CanExecute=True", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SetResource_ReplacesTheBrushAndTheDynamicResourceUserRepaints()
    {
        var window = await ShowAsync("ResourceWindow", AccentedText, static window => window.Resources["LiveAccent"] = new SolidColorBrush(Colors.Red));

        try
        {
            var answer = await host.TextAsync("set_resource", ("key", "LiveAccent"), ("value", "#FF00FF00"), ("element", "#Accented"));
            var color = await host.RunAsync(() => ((SolidColorBrush)((TextBlock)window.Content).Foreground).Color);

            Assert.Matches(@"^set LiveAccent in e\d+ Window #ResourceWindow: #FFFF0000 -> #FF00FF00", answer);
            Assert.Equal(Color.FromRgb(0x00, 0xFF, 0x00), color);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    [Fact]
    public async Task SetResource_AnUnknownKey_IsRefusedWithARemedy()
    {
        var answer = await host.TextAsync("set_resource", ("key", "NoSuchResource"), ("value", "1"));

        Assert.StartsWith("ERROR OperationFailed: no resource dictionary in scope defines 'NoSuchResource'", answer, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Interact_WithDiff_ListsTheElementsTheExpandAdded()
    {
        var window = await ShowAsync("DiffWindow", static () => new Expander { Name = "DiffExpander", Header = "More", Content = new TextBlock { Name = "DiffDetails", Text = "Shown after expand" } }, null);

        try
        {
            var answer = await host.TextAsync("interact", ("element", "#DiffExpander"), ("action", "expand"), ("diff", "true"));

            Assert.Matches(@"changed: \+[1-9]\d* -\d+", answer);
            Assert.Matches(@"\n\+ e\d+ TextBlock #DiffDetails ""Shown after expand""", answer);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    [Fact]
    public async Task FindElements_Query_MatchesTheNameOfTheSaveButton()
    {
        var found = await host.TextAsync("find_elements", ("query", "saveBut"), ("root", "#HostWindow"));

        Assert.Matches(@"e\d+ Button #SaveButton", found);
    }

    [Fact]
    public async Task AnUnknownSelector_ListsTheClosestElements()
    {
        var answer = await host.TextAsync("get_property", ("element", "#SaveButon"), ("name", "Content"));

        Assert.StartsWith("ERROR ElementNotFound: no element matches '#SaveButon'; closest:", answer, StringComparison.Ordinal);
        Assert.Matches(@"\ne\d+ Button #SaveButton", answer);
    }

    [Fact]
    public async Task GetTree_AListItemWhoseContentIsAnObject_ShowsTheTextItRenders()
    {
        var window = await ShowAsync("TagWindow", static () => new ListBox { Name = "TagList", ItemsSource = new[] { new Tag("Orders") } }, null);

        try
        {
            var tree = await host.TextAsync("get_tree", ("element", "#TagList"));

            Assert.Matches(@"e\d+ ListBoxItem ""Orders""", tree);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    [Fact]
    public async Task Interact_ClickOnAButtonWhoseCommandCannotExecute_SaysWhichCommandDisabledIt()
    {
        var window = await ShowAsync("CommandWindow", static () => new Button { Name = "Blocked", Content = "Go", Command = new NeverCommand() }, null);

        try
        {
            var answer = await host.TextAsync("interact", ("element", "#Blocked"));

            Assert.Contains("is disabled: its Command NeverCommand answers CanExecute=False", answer, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    [Fact]
    public async Task TraceLog_AfterAnExceptionTheAppHandled_ShowsItWithItsFrame()
    {
        WpfAgentInspector.Agent.Diagnostics.ExceptionLog.Watch(host.Dispatcher);
        host.Dispatcher.UnhandledException += HandleOurs;

        try
        {
            await host.RunAsync(static () => Dispatcher.CurrentDispatcher.BeginInvoke(static () => throw new InvalidOperationException("integration failure")).Priority);
            await host.RunAsync(static () => true, DispatcherPriority.ApplicationIdle);

            var log = await host.TextAsync("trace_log", ("filter", "integration failure"));

            Assert.Matches(@"Exception on UI thread \d+: System\.InvalidOperationException: integration failure", log);
        }
        finally
        {
            host.Dispatcher.UnhandledException -= HandleOurs;
        }
    }

    private static void HandleOurs(object sender, DispatcherUnhandledExceptionEventArgs failure) =>
        failure.Handled = failure.Exception is InvalidOperationException { Message: "integration failure" };

    private static UIElement AuditPanel()
    {
        var panel = new StackPanel();
        var themed = new TextBlock { Name = "Themed", Text = "themed" };

        themed.SetResourceReference(TextBlock.ForegroundProperty, "AuditTheme");
        panel.Children.Add(new TextBlock { Name = "TooLong", Width = 40, Text = "A label far too long for forty pixels" });
        panel.Children.Add(new Border { Name = "Invented", Width = 10, Height = 10, Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xC1, 0x07)) });
        panel.Children.Add(new Button { Name = "IconOnly", Width = 24, Height = 24, Content = new Ellipse { Width = 8, Height = 8 } });
        panel.Children.Add(themed);

        return panel;
    }

    private static UIElement AccentedText()
    {
        var text = new TextBlock { Name = "Accented", Text = "accent" };

        text.SetResourceReference(TextBlock.ForegroundProperty, "LiveAccent");

        return text;
    }

    private Task<Window> ShowAsync(string name, Func<UIElement> content, Action<Window>? setup) =>
        host.RunAsync(() =>
        {
            var window = new Window { Name = name, Width = 420, Height = 220, ShowActivated = false };

            setup?.Invoke(window);
            window.Content = content();
            window.Show();
            window.UpdateLayout();

            return window;
        });

    private Task<bool> CloseAsync(Window window) =>
        host.RunAsync(() =>
        {
            window.Close();

            return true;
        });

    private sealed record Tag(string Name)
    {
        public override string ToString() => Name;
    }

    private sealed class NeverCommand : ICommand
    {
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => false;

        public void Execute(object? parameter)
        {
        }
    }

    [Fact]
    public async Task AuditUi_NeverRealizesADeferredResource_SoOneThatThrowsWhenBuiltDoesNotBreakIt()
    {
        var window = await ShowAsync("DeferredWindow", static () => new TextBlock { Name = "Plain", Text = "ok" }, static window => window.Resources = DeferredDictionary());

        try
        {
            var report = await host.TextAsync("audit_ui", ("element", "#DeferredWindow"));

            Assert.StartsWith("audit_ui: 0 clipped text", report, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    private static ResourceDictionary DeferredDictionary() =>
        (ResourceDictionary)Application.LoadComponent(new Uri("/WpfAgentInspector.IntegrationTests;component/DeferredResources.xaml", UriKind.Relative));

    [Fact]
    public async Task Interact_AnActionThatDetachesItsOwnTarget_DiffsTheSameWindowBeforeAndAfter()
    {
        var window = await ShowAsync("VanishWindow", static () => new Grid { Children = { VanishingButton() } }, null);

        try
        {
            var answer = await host.TextAsync("interact", ("element", "#Vanish"), ("diff", "true"));

            Assert.DoesNotContain("Window #VanishWindow", answer, StringComparison.Ordinal);
            Assert.Contains("- e", answer, StringComparison.Ordinal);
            Assert.Contains("\"gone\"", answer, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    private static Button VanishingButton()
    {
        var button = new Button { Name = "Vanish", Content = "vanish" };

        button.Click += static (sender, _) =>
        {
            var self = (Button)sender;
            var grid = (Grid)self.Parent;

            grid.Children.Remove(self);
            grid.Children.Add(new TextBlock { Text = "gone" });
        };

        return button;
    }

    [Fact]
    public async Task AuditUi_ATemplatePartShowingABoundPaletteBrush_IsNotOffThemeButALiteralOnTheButtonIsReportedOnce()
    {
        var window = await ShowAsync("PaletteWindow", static () => PaletteButtons(), null);

        try
        {
            var report = await host.TextAsync("audit_ui", ("element", "#PaletteWindow"));

            Assert.Contains("1 off-theme colours (1 uses)", report, StringComparison.Ordinal);
            Assert.Contains("#FF123456 x1: ", report, StringComparison.Ordinal);
            Assert.DoesNotContain("#FF009345", report, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    private static StackPanel PaletteButtons()
    {
        var border = new FrameworkElementFactory(typeof(Border));

        border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));

        var template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        var bound = new Button { Name = "Bound", Template = template, Width = 40, Height = 20, DataContext = new { Accent = new SolidColorBrush(Color.FromRgb(0x00, 0x93, 0x45)) }, Content = "b" };
        var literal = new Button { Name = "Literal", Template = template, Width = 40, Height = 20, Background = new SolidColorBrush(Color.FromRgb(0x12, 0x34, 0x56)), Content = "l" };

        bound.SetBinding(Control.BackgroundProperty, new System.Windows.Data.Binding("Accent"));

        return new StackPanel { Children = { bound, literal } };
    }

    [Fact]
    public async Task AuditUi_ADisplayModeTextExactlyAsWideAsItRenders_IsNotReportedAsClipped()
    {
        var window = await ShowAsync("DisplayModeWindow", static () => DisplayModeTextAsWideAsItRenders("Test Tools"), null);

        try
        {
            var report = await host.TextAsync("audit_ui", ("element", "#DisplayModeWindow"));

            Assert.StartsWith("audit_ui: 0 clipped text", report, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    private static StackPanel DisplayModeTextAsWideAsItRenders(string text)
    {
        var block = new TextBlock { Name = "DisplayMode", Text = text, FontFamily = new FontFamily("Arial"), FontSize = 11 };

        TextOptions.SetTextFormattingMode(block, TextFormattingMode.Display);
        block.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        block.Width = block.DesiredSize.Width;

        return new StackPanel { Orientation = Orientation.Horizontal, Children = { block } };
    }

    [Fact]
    public async Task GetResources_AResourceOwnedByAnotherUiThread_IsListedByTypeInsteadOfFailingTheCall()
    {
        var foreign = BrushOwnedByAnotherThread();
        var window = await ShowAsync("ForeignResourceWindow", static () => new TextBlock { Name = "Foreign", Text = "ok" }, window => window.Resources.Add("ForeignBrush", foreign));

        try
        {
            var listing = await host.TextAsync("get_resources", ("element", "#Foreign"));

            Assert.DoesNotContain("ERROR", listing, StringComparison.Ordinal);
            Assert.Contains("ForeignBrush = {SolidColorBrush owned by another UI thread}", listing, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    private static SolidColorBrush BrushOwnedByAnotherThread()
    {
        SolidColorBrush? brush = null;
        var owner = new Thread(() => brush = new SolidColorBrush(Colors.Teal));

        owner.Start();
        owner.Join();

        return brush!;
    }

    [Fact]
    public async Task GetResources_ListsADeferredResourceAsNotCreatedInsteadOfBuildingIt()
    {
        var window = await ShowAsync("DeferredListWindow", static () => new TextBlock { Name = "Listed", Text = "ok" }, static window => window.Resources = DeferredDictionary());

        try
        {
            var listing = await host.TextAsync("get_resources", ("element", "#Listed"));

            Assert.Contains("ThrowsWhenBuilt = (not created yet)", listing, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    [Fact]
    public async Task AuditUi_LeavesTheElementsItVisitsWithoutANewResourceDictionary()
    {
        var window = await ShowAsync("NoAllocationWindow", static () => new TextBlock { Name = "Untouched", Text = "ok" }, null);

        try
        {
            await host.TextAsync("audit_ui", ("element", "#NoAllocationWindow"));

            Assert.Null(await host.RunAsync(() => WpfAgentInspector.Agent.Inspection.ResourceValues.Existing((FrameworkElement)window.Content)));
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    [Fact]
    public async Task AuditUi_StopsAtItsElementBudgetAndSaysSo()
    {
        var report = new WpfAgentInspector.Agent.Inspection.AuditReport(5);

        await host.RunAsync(() => WpfAgentInspector.Agent.Inspection.UiAudit.Run(host.Window, report, 3));

        Assert.Equal(3, report.Checked);
        Assert.Contains("stopped at the element budget", report.Render(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Diff_OfATreeLargerThanTheCaptureLimit_SaysItIsPartialInsteadOfNothing()
    {
        var window = await ShowAsync("LargeWindow", static () => ManyTexts(3200), null);

        try
        {
            var before = await host.RunAsync(() => WpfAgentInspector.Agent.Inspection.TreeSnapshot.Capture(window));
            var diff = await host.RunAsync(() => WpfAgentInspector.Agent.Inspection.TreeSnapshot.Diff(before, WpfAgentInspector.Agent.Inspection.TreeSnapshot.Capture(window)));

            Assert.True(before.Partial);
            Assert.Contains("(partial: the window has more than 3000 nodes", diff, StringComparison.Ordinal);
        }
        finally
        {
            await CloseAsync(window);
        }
    }

    private static ScrollViewer ManyTexts(int count)
    {
        var panel = new StackPanel();

        for (var index = 0; index < count; index++)
            panel.Children.Add(new TextBlock { Text = index.ToString(System.Globalization.CultureInfo.InvariantCulture) });

        return new ScrollViewer { Content = panel };
    }
}
