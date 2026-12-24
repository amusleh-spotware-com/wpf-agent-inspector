using System.Windows;

namespace WpfAgentInspector.IntegrationTests;

internal static class TestWindows
{
    public static Task<Window> ShowAsync(this WpfHost host, string name, Func<UIElement> content) =>
        host.RunAsync(() =>
        {
            var window = new Window { Name = name, Title = name + " title", Width = 420, Height = 220, ShowActivated = false, Content = content() };

            window.Show();
            window.UpdateLayout();

            return window;
        });

    public static Task<bool> CloseAsync(this WpfHost host, params Window?[] windows) =>
        host.RunAsync(() =>
        {
            foreach (var window in windows)
                window?.Close();

            return true;
        });
}
