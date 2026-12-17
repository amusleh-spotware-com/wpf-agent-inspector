using System.Windows;
using System.Windows.Threading;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Protocol;

namespace WpfAgentInspector.IntegrationTests;

public sealed class WpfHost : IAsyncLifetime
{
    private readonly TaskCompletionSource<Dispatcher> started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CommandRouter router = CommandRouter.Create();
    private Thread? thread;
    private uint nextId;

    public Dispatcher Dispatcher { get; private set; } = null!;

    public Window Window { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        WpfAgentInspector.Agent.Diagnostics.TraceLog.Install();
        thread = new Thread(Run) { IsBackground = true, Name = "WpfHost UI thread" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Dispatcher = await started.Task;
        Window = await RunAsync(SampleWindow.Create);
        await RunAsync(() => true, DispatcherPriority.ContextIdle);
    }

    public async ValueTask DisposeAsync()
    {
        await RunAsync(() =>
        {
            Window.Close();

            return true;
        });
        Dispatcher.InvokeShutdown();
    }

    public Task<T> RunAsync<T>(Func<T> work, DispatcherPriority priority = DispatcherPriority.Send) =>
        Dispatcher.InvokeAsync(work, priority).Task;

    internal async Task<AgentReply> SendAsync(string command, params (string Name, string Value)[] arguments)
    {
        var request = new AgentRequest(Interlocked.Increment(ref nextId), command, [.. arguments.Select(static pair => new KeyValuePair<string, string>(pair.Name, pair.Value))]);

        return await router.DispatchAsync(request, TestContext.Current.CancellationToken);
    }

    public async Task<string> TextAsync(string command, params (string Name, string Value)[] arguments) =>
        (await SendAsync(command, arguments)).Text;

    private void Run()
    {
        started.SetResult(Dispatcher.CurrentDispatcher);
        Dispatcher.Run();
    }
}

[CollectionDefinition(nameof(WpfCollection))]
public sealed class WpfCollection : ICollectionFixture<WpfHost>;
