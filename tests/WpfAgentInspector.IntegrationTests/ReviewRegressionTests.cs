using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class ReviewRegressionTests(WpfHost host)
{
    [Fact]
    public async Task Revert_OfATwoWayBoundText_RestoresTheTextAndTheViewModel()
    {
        var model = new NameModel { Name = "original" };
        var window = await host.RunAsync(() => Shown("RevertWindow", Bound(model)));

        try
        {
            await host.TextAsync("set_property", ("element", "#BoundBox"), ("name", "Text"), ("value", "edited"));
            var reverted = await host.TextAsync("set_property", ("element", "#BoundBox"), ("name", "Text"), ("revert", "true"));

            Assert.Contains("Text = \"original\"", reverted, StringComparison.Ordinal);
            Assert.Equal("original", model.Name);
            Assert.Equal("original", await host.RunAsync(() => ((TextBox)window.Content).Text));
        }
        finally
        {
            await host.RunAsync(() => { window.Close(); return true; });
        }
    }

    [Fact]
    public async Task Snapshot_OfAWindowThatClosed_DoesNotKeepItAlive_AndDiffSaysItIsGone()
    {
        var reference = await SnapshotThenCloseAsync();

        for (var attempt = 0; attempt < 5 && reference.IsAlive; attempt++)
        {
            await host.RunAsync(static () => true, System.Windows.Threading.DispatcherPriority.ContextIdle);
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(reference.IsAlive, "the snapshot kept the closed window alive");
        Assert.StartsWith("ERROR OperationFailed: the element snapshot 'leak' was taken of is gone", await host.TextAsync("snapshot", ("name", "leak"), ("action", "diff")), StringComparison.Ordinal);
    }

    private async Task<WeakReference> SnapshotThenCloseAsync()
    {
        var window = await host.RunAsync(static () => Shown("LeakWindow", new TextBlock { Name = "LeakText", Text = "leak" }));
        var reference = new WeakReference(window);

        await host.TextAsync("snapshot", ("name", "leak"), ("element", "#LeakWindow"));
        await host.RunAsync(() => { window.Close(); return true; });

        return reference;
    }

    private static TextBox Bound(NameModel model)
    {
        var box = new TextBox { Name = "BoundBox", DataContext = model };

        box.SetBinding(TextBox.TextProperty, new Binding(nameof(NameModel.Name)) { Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.PropertyChanged });

        return box;
    }

    private static Window Shown(string name, UIElement content)
    {
        var window = new Window { Name = name, Width = 300, Height = 120, ShowActivated = false, Content = content };

        window.Show();
        window.UpdateLayout();

        return window;
    }

    private sealed class NameModel
    {
        public string Name { get; set; } = string.Empty;
    }
}
