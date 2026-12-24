using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed partial class PointerSafetyTests(WpfHost host)
{
    private const string DialogTitle = "Gesture dialog";
    private const int OkButton = 1;
    private const uint ButtonDown = 0x0201;
    private const uint ButtonUp = 0x0202;
    private const uint Close = 0x0010;
    private const nint InsideTheButton = 0x0005_0005;

    [Fact]
    public async Task SendInput_AClickWhoseHandlerOpensADialog_LeavesTheUsersButtonPressAlone()
    {
        var chosen = new TaskCompletionSource<MessageBoxResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        var window = await host.ShowAsync("DialogWindow", () => Pressable("Asking", border => border.MouseLeftButtonUp += (_, _) => chosen.SetResult(MessageBox.Show("Keep it?", DialogTitle, MessageBoxButton.OKCancel))));

        try
        {
            var answer = await host.TextAsync("send_input", ("element", "#Asking"), ("click", "left"));
            var button = GetDlgItem(FindWindow("#32770", DialogTitle), OkButton);

            PostMessage(button, ButtonDown, 1, InsideTheButton);
            await Task.Delay(600, TestContext.Current.CancellationToken);
            PostMessage(button, ButtonUp, 0, InsideTheButton);

            Assert.StartsWith("input sent - the app opened a modal dialog", answer, StringComparison.Ordinal);
            Assert.Equal(MessageBoxResult.OK, await chosen.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        }
        finally
        {
            PostMessage(FindWindow("#32770", DialogTitle), Close, 0, 0);
            await host.CloseAsync(window);
        }
    }

    [Fact]
    public async Task SendInput_AHandlerThatThrows_IsReportedAsTheAppsOwn_AndLeavesNoMouseCapture()
    {
        var window = await host.ShowAsync("TitleBarWindow", static () => Pressable("TitleBar", static border => border.MouseLeftButtonDown += (_, _) =>
        {
            border.CaptureMouse();
            Window.GetWindow(border).DragMove();
        }));

        try
        {
            var reply = await host.SendAsync("send_input", ("element", "#TitleBar"), ("dragTo", "100,0"));

            Assert.StartsWith("ERROR OperationFailed: the app's own code threw InvalidOperationException while the gesture was raised: ", reply.Text, StringComparison.Ordinal);
            Assert.Contains("\nremedy: if the handler needs the real mouse, as Window.DragMove does, retry with mode=os", reply.Text, StringComparison.Ordinal);
            Assert.Null(await host.RunAsync(static () => Mouse.Captured));
        }
        finally
        {
            await host.CloseAsync(window);
        }
    }

    private static Border Pressable(string name, Action<Border> listen)
    {
        var border = new Border { Name = name, Width = 80, Height = 40, Background = Brushes.White };

        listen(border);

        return border;
    }

    [LibraryImport("user32.dll", EntryPoint = "FindWindowW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindow(string className, string title);

    [LibraryImport("user32.dll")]
    private static partial nint GetDlgItem(nint dialog, int id);

    [LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, uint message, nint wide, nint extra);
}
