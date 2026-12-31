using System.Windows;
using System.Windows.Threading;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.IntegrationTests;

internal sealed class SecondUiThread(Window window) : IAsyncDisposable
{
    private static readonly TimeSpan LongestHang = TimeSpan.FromSeconds(30);

    private int hanging;

    public static async Task<SecondUiThread> ShowAsync(string name)
    {
        var shown = new TaskCompletionSource<Window>(TaskCreationOptions.RunContinuationsAsynchronously);

        _ = ImagingThread.RunAsync(() => Run(name, shown), TestContext.Current.CancellationToken);

        return new SecondUiThread(await shown.Task);
    }

    public Task<double> WidthAsync() => window.Dispatcher.InvokeAsync(() => window.ActualWidth).Task;

    public Task CloseAsync() => window.Dispatcher.InvokeAsync(window.Close).Task;

    public async Task HangAsync()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        Volatile.Write(ref hanging, 1);
        _ = window.Dispatcher.InvokeAsync(() =>
        {
            entered.SetResult();
            SpinWait.SpinUntil(() => Volatile.Read(ref hanging) is 0, LongestHang);
        });

        await entered.Task;
    }

    public void Release() => Volatile.Write(ref hanging, 0);

    public async ValueTask DisposeAsync()
    {
        Release();
        await CloseAsync();
        window.Dispatcher.BeginInvokeShutdown(DispatcherPriority.Background);
    }

    private static bool Run(string name, TaskCompletionSource<Window> shown)
    {
        var window = new Window { Name = name, Width = 420, Height = 220, ShowActivated = false };

        window.Show();
        window.UpdateLayout();
        shown.SetResult(window);
        Dispatcher.Run();

        return true;
    }
}
