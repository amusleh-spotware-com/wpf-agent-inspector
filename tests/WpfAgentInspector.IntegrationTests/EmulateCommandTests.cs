using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class EmulateCommandTests(WpfHost host) : IAsyncLifetime
{
    private const string ClassicTheme = "/PresentationFramework.Classic;component/themes/classic.xaml";

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await host.TextAsync("emulate", ("reset", "true"));

    [Fact]
    public async Task SizeAndScale_ChangeTheWindow_AndResetRestoresTheLocalValues()
    {
        var answer = await host.TextAsync("emulate", ("width", "500"), ("height", "400"), ("scale", "2"));
        var shown = await host.RunAsync(() => (host.Window.ActualWidth, host.Window.ActualHeight, Scale: Root().LayoutTransform.Value.M11));
        var reset = await host.TextAsync("emulate", ("reset", "true"));
        var restored = await host.RunAsync(() => (host.Window.ActualWidth, host.Window.ActualHeight, Local: Root().ReadLocalValue(FrameworkElement.LayoutTransformProperty)));

        Assert.EndsWith(": size (was 640x480), layout scale 2 (not a monitor DPI change)\nnext: audit_ui", answer, StringComparison.Ordinal);
        Assert.Equal(500, shown.ActualWidth, 1.0);
        Assert.Equal(400, shown.ActualHeight, 1.0);
        Assert.Equal(2, shown.Scale);
        Assert.StartsWith("reset, every emulated value is back to its original: e", reset, StringComparison.Ordinal);
        Assert.Equal(640, restored.ActualWidth, 1.0);
        Assert.Equal(480, restored.ActualHeight, 1.0);
        Assert.Same(DependencyProperty.UnsetValue, restored.Local);
        Assert.Equal("nothing is emulated", await host.TextAsync("emulate"));
    }

    [Fact]
    public async Task ASecondScale_StartsFromTheOriginal_NotFromTheFirstScale()
    {
        await host.TextAsync("emulate", ("scale", "2"));
        await host.TextAsync("emulate", ("scale", "1.5"));

        Assert.Equal(1.5, await host.RunAsync(() => Root().LayoutTransform.Value.M11));
    }

    [Fact]
    public async Task AMaximizedWindow_IsRestoredForTheSize_AndMaximizedAgainByReset()
    {
        await host.RunAsync(() =>
        {
            host.Window.ShowActivated = true;

            return host.Window.WindowState = WindowState.Maximized;
        });
        await host.TextAsync("emulate", ("width", "500"));
        var shown = await host.RunAsync(() => (host.Window.WindowState, host.Window.ActualWidth));
        await host.TextAsync("emulate", ("reset", "true"));
        var restored = await host.RunAsync(() => host.Window.WindowState);
        var normal = await host.RunAsync(() =>
        {
            host.Window.WindowState = WindowState.Normal;
            host.Window.ShowActivated = false;
            host.Window.UpdateLayout();

            return host.Window.ActualWidth;
        });

        Assert.Equal(WindowState.Normal, shown.WindowState);
        Assert.Equal(500, shown.ActualWidth, 1.0);
        Assert.Equal(WindowState.Maximized, restored);
        Assert.Equal(640, normal, 1.0);
    }

    [Fact]
    public async Task ATwoWayBoundWidth_KeepsItsSource_AndItsBindingAfterReset()
    {
        var source = await host.RunAsync(() =>
        {
            var holder = new FrameworkElement { Tag = 640.0 };

            host.Window.SetBinding(FrameworkElement.WidthProperty, new Binding(nameof(FrameworkElement.Tag)) { Source = holder, Mode = BindingMode.TwoWay });

            return holder;
        });
        await host.TextAsync("emulate", ("width", "500"));
        var during = await host.RunAsync(() => (host.Window.ActualWidth, source.Tag));
        await host.TextAsync("emulate", ("reset", "true"));
        var after = await host.RunAsync(() =>
        {
            var bound = BindingOperations.IsDataBound(host.Window, FrameworkElement.WidthProperty);

            BindingOperations.ClearBinding(host.Window, FrameworkElement.WidthProperty);
            host.Window.Width = 640;

            return (Bound: bound, source.Tag);
        });

        Assert.Equal(500, during.ActualWidth, 1.0);
        Assert.Equal(640.0, during.Tag);
        Assert.True(after.Bound);
        Assert.Equal(640.0, after.Tag);
    }

    [Fact]
    public async Task Culture_ReachesTheUiThreadAndTheWindowLanguage_AndResetRestoresBoth()
    {
        var before = await host.RunAsync(Cultures);
        var answer = await host.TextAsync("emulate", ("culture", "de-DE"));
        var shown = await host.RunAsync(Cultures);
        await host.TextAsync("emulate", ("reset", "true"));
        var restored = await host.RunAsync(Cultures);
        var local = await host.RunAsync(() => host.Window.ReadLocalValue(FrameworkElement.LanguageProperty));

        Assert.StartsWith("culture de-DE German (Germany) (was ", answer, StringComparison.Ordinal);
        Assert.Equal("de-DE de-DE de-de", shown);
        Assert.Equal(before, restored);
        Assert.Same(DependencyProperty.UnsetValue, local);
    }

    [Fact]
    public async Task Text_LengthensBoundAndTemplatedTexts_AndResetRestoresTheBinding()
    {
        var tree = await host.TextAsync("get_tree", ("element", "#Panel"), ("depth", "20"));
        var before = await host.RunAsync(() => Status().Text);
        var answer = await host.TextAsync("emulate", ("text", "1.5"));
        var longer = await host.RunAsync(() => Status().Text);
        await host.TextAsync("emulate", ("reset", "true"));
        var bound = await host.RunAsync(() => BindingOperations.IsDataBound(Status(), TextBlock.TextProperty));

        Assert.Matches(@": \d+ texts x1\.5\nnext: audit_ui$", answer);
        Assert.StartsWith(before + " ", longer, StringComparison.Ordinal);
        Assert.Equal((int)Math.Ceiling(before.Length * 1.5), longer.Length);
        Assert.True(bound);
        Assert.Equal(tree, await host.TextAsync("get_tree", ("element", "#Panel"), ("depth", "20")));
    }

    [Fact]
    public async Task Text_LeavesInlineContentAlone()
    {
        var block = await host.RunAsync(() =>
        {
            var created = new TextBlock();

            created.Inlines.Add(new Run("Plain "));
            created.Inlines.Add(new Bold(new Run("bold")));
            Panel().Children.Add(created);
            created.UpdateLayout();

            return created;
        });
        var before = await host.RunAsync(() => (block.Text, block.Inlines.Count));
        await host.TextAsync("emulate", ("text", "2"));
        var during = await host.RunAsync(() => (block.Text, block.Inlines.Count));
        await host.RunAsync(() =>
        {
            Panel().Children.Remove(block);

            return true;
        });

        Assert.Equal(2, before.Count);
        Assert.Equal(before, during);
    }

    [Fact]
    public async Task Theme_SwapsTheMergedDictionaryInPlace_AndAFailedLoadChangesNothing()
    {
        Assert.StartsWith("ERROR Unsupported: the app has no Application object", await host.TextAsync("emulate", ("theme", ClassicTheme)), StringComparison.Ordinal);
        var swap = await host.RunAsync(() =>
        {
            var original = new ResourceDictionary { ["Accent"] = Brushes.Red };
            var root = new ResourceDictionary { MergedDictionaries = { original } };
            var error = Assert.Throws<AgentException>(() => ThemeEmulation.Apply(root, "/PresentationFramework.Classic;component/themes/missing.xaml", null));
            var untouched = ReferenceEquals(original, root.MergedDictionaries[0]);

            ThemeEmulation.Apply(root, ClassicTheme, "inline");
            var shown = root.MergedDictionaries[0].Source.OriginalString;
            var line = Assert.Single(ThemeEmulation.Lines());
            ThemeEmulation.Restore();

            return (error.Code, Untouched: untouched, Shown: shown, Line: line, Restored: ReferenceEquals(original, Assert.Single(root.MergedDictionaries)));
        });

        Assert.Equal(("OperationFailed", true, ClassicTheme, "theme " + ClassicTheme + " in place of (inline)", true), swap);
    }

    [Fact]
    public async Task StoppingTheAgent_RestoresWhatWasEmulated()
    {
        await host.TextAsync("emulate", ("width", "500"));
        await Emulation.ReleaseAsync();

        Assert.Equal(640, await host.RunAsync(() => host.Window.ActualWidth), 1.0);
    }

    [Theory]
    [InlineData("scale", "4", "'4' is not a number from 1 to 3 for scale")]
    [InlineData("text", "0.5", "'0.5' is not a number from 1 to 2 for text")]
    [InlineData("culture", "not a culture", "'not a culture' is not a culture name like de-DE for culture")]
    [InlineData("replace", "Light", "the 'theme' argument is required")]
    public async Task AnInvalidSetting_IsRefusedBeforeAnythingChanges(string name, string value, string message)
    {
        var answer = await host.TextAsync("emulate", ("width", "500"), (name, value));

        Assert.StartsWith("ERROR InvalidArgument: " + message, answer, StringComparison.Ordinal);
        Assert.Equal(640, await host.RunAsync(() => host.Window.ActualWidth), 1.0);
    }

    private FrameworkElement Root() => (FrameworkElement)VisualTreeHelper.GetChild(host.Window, 0);

    private StackPanel Panel() => (StackPanel)host.Window.Content;

    private TextBlock Status() => Panel().Children.OfType<TextBlock>().Single(static block => block.Name is "StatusText");

    private string Cultures() => CultureInfo.CurrentCulture.Name + " " + CultureInfo.CurrentUICulture.Name + " " + host.Window.Language.IetfLanguageTag;
}
