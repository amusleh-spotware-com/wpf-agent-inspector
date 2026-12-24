using System.Windows.Controls;
using System.Windows.Threading;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class WatchCommandTests(WpfHost host) : IAsyncLifetime
{
    private const string Block = "#WatchedBlock";

    private readonly SampleModel model = new();
    private TextBlock block = null!;

    public async ValueTask InitializeAsync()
    {
        block = await host.RunAsync(() => Shown(new TextBlock { Name = "WatchedBlock", Text = "start", DataContext = model }));
        await SettleAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await host.TextAsync("watch_property", ("action", "stop"));
        await host.RunAsync(() => Removed(block));
    }

    [Fact]
    public async Task WatchProperty_RecordsEveryChangeOfADependencyProperty_WithOldNewSourceAndCaller()
    {
        var started = await host.TextAsync("watch_property", ("action", "start"), ("element", Block), ("name", "Text"));

        await host.RunAsync(() => Write(block, "busy"));
        await host.RunAsync(() => Write(block, "done"));

        var read = await host.TextAsync("watch_property", ("element", Block));

        Assert.Matches(@"^watching e\d+ TextBlock #WatchedBlock \.Text = ""start"" - act, then watch_property action=read", started);
        Assert.StartsWith("2 changes", read, StringComparison.Ordinal);
        Assert.Matches(@"\n#\d+ \+\d+\.\d{3}s e\d+ TextBlock #WatchedBlock \.Text ""start"" -> ""busy"" source=Local by WatchCommandTests\.Write", read);
        Assert.Matches(@"\n#\d+ \+\d+\.\d{3}s e\d+ TextBlock #WatchedBlock \.Text ""busy"" -> ""done"" source=Local by WatchCommandTests\.Write", read);
    }

    [Fact]
    public async Task WatchProperty_FollowsAViewModelProperty_AndItsReplacedDataContext()
    {
        await host.TextAsync("watch_property", ("action", "start"), ("element", Block), ("name", "Status"));
        model.Status = "Loading";
        await host.RunAsync(() => block.DataContext = new SampleModel { Status = "Other" });
        model.Status = "Ignored";
        await host.RunAsync(() => ((SampleModel)block.DataContext).Status = "Failed");

        var read = await host.TextAsync("watch_property", ("element", Block), ("name", "Status"));

        Assert.StartsWith("3 changes", read, StringComparison.Ordinal);
        Assert.Contains(".Status \"Ready\" -> \"Loading\" source=CLR by SampleModel.set_Status < WatchCommandTests.", read, StringComparison.Ordinal);
        Assert.Contains(".Status \"Loading\" -> \"Other\" source=new DataContext", read, StringComparison.Ordinal);
        Assert.Contains(".Status \"Other\" -> \"Failed\" source=CLR", read, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WatchProperty_Stop_EndsTheRecording_AndKeepsWhatWasRecorded()
    {
        await host.TextAsync("watch_property", ("action", "start"), ("element", Block), ("name", "Text"));
        await host.RunAsync(() => Write(block, "before"));

        var stopped = await host.TextAsync("watch_property", ("action", "stop"), ("element", Block));

        await host.RunAsync(() => Write(block, "after"));

        var read = await host.TextAsync("watch_property", ("element", Block));

        Assert.StartsWith("stopped 1 watches", stopped, StringComparison.Ordinal);
        Assert.StartsWith("1 changes", read, StringComparison.Ordinal);
        Assert.EndsWith("nothing is watched now - action=start", read, StringComparison.Ordinal);
        Assert.DoesNotContain("\"after\"", read, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WatchProperty_EndsByItself_WhenTheElementIsUnloaded()
    {
        var started = await host.TextAsync("watch_property", ("action", "start"), ("element", Block), ("name", "Text"));
        var id = started.Split(' ')[1];

        await host.RunAsync(() => Removed(block));
        await SettleAsync();
        await host.RunAsync(() => Write(block, "unseen"));

        var read = await host.TextAsync("watch_property", ("element", id));

        Assert.StartsWith("1 changes", read, StringComparison.Ordinal);
        Assert.Contains(".Text watch ended: the element was unloaded\nnothing is watched now", read, StringComparison.Ordinal);
    }

    [Fact]
    public async Task WatchProperty_WithoutAnElement_ListsEveryWatch()
    {
        await host.TextAsync("watch_property", ("action", "start"), ("element", Block), ("name", "Text"));
        await host.TextAsync("watch_property", ("action", "start"), ("element", Block), ("name", "Status"));

        var read = await host.TextAsync("watch_property");
        var stopped = await host.TextAsync("watch_property", ("action", "stop"));

        Assert.Matches(@"\nwatching now: e\d+ TextBlock #WatchedBlock \.Text = ""start""; e\d+ TextBlock #WatchedBlock \.Status = ""Ready""$", read);
        Assert.StartsWith("stopped 2 watches", stopped, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("read", "#NoSuchElement", "Text", "ERROR ElementNotFound: ")]
    [InlineData("start", Block, "Nonsense", "ERROR PropertyNotFound: ")]
    [InlineData("start", Block, "Inlines", "ERROR Unsupported: ")]
    [InlineData("rewind", Block, "Text", "ERROR InvalidArgument: ")]
    public async Task WatchProperty_RefusesWhatItCannotWatch(string action, string element, string name, string expected)
    {
        var reply = await host.SendAsync("watch_property", ("action", action), ("element", element), ("name", name));

        Assert.False(reply.Succeeded);
        Assert.StartsWith(expected, reply.Text, StringComparison.Ordinal);
        Assert.Contains("\nremedy: ", reply.Text, StringComparison.Ordinal);
    }

    private static bool Write(TextBlock target, string text)
    {
        target.Text = text;

        return true;
    }

    private TextBlock Shown(TextBlock added)
    {
        ((StackPanel)host.Window.Content).Children.Add(added);

        return added;
    }

    private bool Removed(TextBlock removed)
    {
        ((StackPanel)host.Window.Content).Children.Remove(removed);

        return true;
    }

    private Task<bool> SettleAsync() => host.RunAsync(static () => true, DispatcherPriority.ContextIdle);
}
