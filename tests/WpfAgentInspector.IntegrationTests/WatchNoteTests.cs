using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class WatchNoteTests(WpfHost host) : IAsyncLifetime
{
    private const string MayNotEnd = "\nnote: the element is not loaded now, so this watch may not end by itself - action=stop ends it";
    private const string DoesNotEnd = "\nnote: this target has no Unloaded event, so this watch does not end by itself - action=stop ends it";
    private const string Ended = " watch ended: the element was unloaded\nnothing is watched now";

    private readonly List<Window> windows = [];

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        await host.TextAsync("watch_property", ("action", "stop"));
        await host.CloseAsync([.. windows]);
    }

    [Fact]
    public async Task Start_OnAnElementNeverPutInAWindow_SaysTheWatchMayNotEnd_AndItDoesNot()
    {
        var block = await host.RunAsync(static () => new TextBlock { Text = "start" });

        var started = await StartAsync(block, "Text");
        var read = await host.TextAsync("watch_property", ("element", Handles.Label(block)));

        Assert.EndsWith(MayNotEnd, started, StringComparison.Ordinal);
        Assert.EndsWith(".Text = \"start\"", read, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Start_OnAnElementThatIsLoadedLater_EndsWhenItIsUnloaded()
    {
        var block = await host.RunAsync(static () => new TextBlock { Text = "start" });
        var started = await StartAsync(block, "Text");
        var window = await ShowAsync("LoadedLater", () => block);

        await host.CloseAsync(window);
        await SettleAsync();

        Assert.EndsWith(MayNotEnd, started, StringComparison.Ordinal);
        Assert.Contains(Ended, await host.TextAsync("watch_property", ("element", Handles.Label(block))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Start_OnTheContentOfAnUnselectedTab_SaysMayNotEnd_AndClosingTheWindowEndsIt()
    {
        var hidden = await host.RunAsync(static () => new TextBlock { Text = "start" });
        var window = await ShowAsync("UnselectedTab", () => new TabControl { Items = { new TabItem { Header = "One" }, new TabItem { Header = "Two", Content = hidden } } });
        var started = await StartAsync(hidden, "Text");

        await host.CloseAsync(window);
        await SettleAsync();

        Assert.EndsWith(MayNotEnd, started, StringComparison.Ordinal);
        Assert.Contains(Ended, await host.TextAsync("watch_property", ("element", Handles.Label(hidden))), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Start_OnAViewModel_SaysTheWatchDoesNotEnd_AndOnALoadedElement_SaysNothing()
    {
        var model = new SampleModel();

        await ShowAsync("LoadedNow", static () => new TextBlock { Name = "LoadedBlock", Text = "start" });

        Assert.EndsWith(DoesNotEnd, await StartAsync(model, "Status"), StringComparison.Ordinal);
        Assert.DoesNotContain("note:", await host.TextAsync("watch_property", ("action", "start"), ("element", "#LoadedBlock"), ("name", "Text")), StringComparison.Ordinal);
        GC.KeepAlive(model);
    }

    [Fact]
    public async Task Read_AfterABurst_CountsExactlyTheChangesWithoutACaller()
    {
        var block = await host.RunAsync(static () => new TextBlock { Text = "start" });

        await StartAsync(block, "Text");
        await host.RunAsync(() => Burst(block));

        var read = await host.TextAsync("watch_property", ("element", Handles.Label(block)), ("max", "1000"));
        var lines = read.Split('\n');
        var named = lines.Count(static line => line.Contains(" source=Local by WatchNoteTests.Burst", StringComparison.Ordinal));
        var skipped = lines.Count(static line => line.EndsWith(" source=Local caller=skipped", StringComparison.Ordinal));

        Assert.StartsWith("1000 changes", read, StringComparison.Ordinal);
        Assert.InRange(named, 258, 999);
        Assert.Equal(1000, named + skipped);
        Assert.Contains("\nnote: caller=skipped on " + skipped.ToString(CultureInfo.InvariantCulture) + " of these changes: in one second a watch reads the caller of the first 250 notifications it gets, then of every 100th\nwatching now: ", read, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Read_OfAValueThatSaysCallerSkipped_DoesNotCountIt()
    {
        var block = await host.RunAsync(static () => new TextBlock { Text = "start" });

        await StartAsync(block, "Text");
        await host.RunAsync(() => block.Text = "x caller=skipped");

        var read = await host.TextAsync("watch_property", ("element", Handles.Label(block)));

        Assert.Contains("-> \"x caller=skipped\" source=Local by WatchNoteTests.", read, StringComparison.Ordinal);
        Assert.DoesNotContain("note:", read, StringComparison.Ordinal);
    }

    private static bool Burst(TextBlock block)
    {
        for (var index = 0; index < 1000; index++)
            block.Text = index.ToString(CultureInfo.InvariantCulture);

        return true;
    }

    private async Task<Window> ShowAsync(string name, Func<UIElement> content)
    {
        var window = await host.ShowAsync(name, content);

        windows.Add(window);
        await SettleAsync();

        return window;
    }

    private Task<string> StartAsync(object target, string name) =>
        host.TextAsync("watch_property", ("action", "start"), ("element", Handles.Label(target)), ("name", name));

    private Task SettleAsync() => host.Dispatcher.InvokeAsync(static () => { }, DispatcherPriority.ContextIdle).Task;
}
