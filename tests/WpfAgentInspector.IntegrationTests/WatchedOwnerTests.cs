using System.ComponentModel;
using System.Windows.Controls;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class WatchedOwnerTests(WpfHost host)
{
    [Fact]
    public async Task WatchProperty_WhenAnObjectInTheMiddleOfThePathIsReplaced_FollowsTheNewOne()
    {
        var first = new Row("Ready");
        var second = new Row("Waiting");
        var model = new Rows { Selected = first };
        var window = await host.ShowAsync("RowsOwner", () => new TextBlock { Name = "RowBlock", DataContext = model });

        try
        {
            await host.TextAsync("watch_property", ("action", "start"), ("element", "#RowBlock"), ("name", "Selected.Status"));
            await host.RunAsync(() => model.Selected = second);
            first.Status = "Ignored";
            second.Status = "Done";
            await host.RunAsync(() => model.Selected = null);
            await host.RunAsync(() => model.Selected = first);

            var read = await host.TextAsync("watch_property", ("element", "#RowBlock"));

            Assert.StartsWith("4 changes", read, StringComparison.Ordinal);
            Assert.Contains(".Status \"Ready\" -> \"Waiting\" source=new Selected by ", read, StringComparison.Ordinal);
            Assert.Contains(".Status \"Waiting\" -> \"Done\" source=CLR", read, StringComparison.Ordinal);
            Assert.Contains(".Status lost until Selected changes again: ", read, StringComparison.Ordinal);
            Assert.Contains(".Status not readable -> \"Ignored\" source=new Selected by ", read, StringComparison.Ordinal);
            Assert.EndsWith(".Status = \"Ignored\"", read, StringComparison.Ordinal);
        }
        finally
        {
            await host.TextAsync("watch_property", ("action", "stop"));
            await host.CloseAsync(window);
        }
    }

    [Fact]
    public async Task WatchProperty_RefusedBecauseAGetterInThePathThrows_LeavesNoHandlerInTheApp()
    {
        var model = new Rows { Selected = new Row("Ready") };
        var window = await host.ShowAsync("ThrowingOwner", () => new TextBlock { Name = "ThrowingBlock", DataContext = model });

        try
        {
            var reply = await host.SendAsync("watch_property", ("action", "start"), ("element", "#ThrowingBlock"), ("name", "Selected.Broken.Status"));

            Assert.False(reply.Succeeded, reply.Text);
            Assert.False(model.IsObserved, "a refused watch left its handler on the view model");
        }
        finally
        {
            await host.CloseAsync(window);
        }
    }

    [Fact]
    public async Task WatchProperty_OnAnIndexedPath_SaysThatItFollowsTheItemOfNow()
    {
        var window = await host.ShowAsync("IndexedOwner", static () => new TextBlock { Name = "IndexedBlock", DataContext = new Rows { All = [new Row("Ready")] } });

        try
        {
            var started = await host.TextAsync("watch_property", ("action", "start"), ("element", "#IndexedBlock"), ("name", "All[0].Status"));

            Assert.EndsWith("\nnote: [index] follows the item that is there now, not a later one in its place", started, StringComparison.Ordinal);
        }
        finally
        {
            await host.TextAsync("watch_property", ("action", "stop"));
            await host.CloseAsync(window);
        }
    }

    private sealed class Rows : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public bool IsObserved => PropertyChanged is not null;

        public List<Row> All { get; init; } = [];

        public Row? Selected
        {
            get;
            set
            {
                field = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Selected)));
            }
        }
    }

    private sealed class Row(string status) : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public Row Broken => throw new InvalidOperationException("no row behind " + Status);

        public string Status
        {
            get;
            set
            {
                field = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Status)));
            }
        } = status;
    }
}
