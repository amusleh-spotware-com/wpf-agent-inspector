using System.Windows;

namespace WpfAgentInspector.IntegrationTests;

internal sealed class TemporaryWindow(WpfHost host, Window window) : IAsyncDisposable
{
    public static async Task<TemporaryWindow> ShowAsync(WpfHost host, string name, Func<UIElement> content) =>
        new(host, await host.RunAsync(() => Shown(new Window { Name = name, Width = 420, Height = 220, ShowActivated = false, Content = content() })));

    public async ValueTask DisposeAsync() => await host.RunAsync(() => Closed(window));

    private static Window Shown(Window window)
    {
        window.Show();
        window.UpdateLayout();

        return window;
    }

    private static bool Closed(Window window)
    {
        window.Close();

        return true;
    }
}
