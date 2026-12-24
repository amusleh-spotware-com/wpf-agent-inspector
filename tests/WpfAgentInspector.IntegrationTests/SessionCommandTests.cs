using System.Windows.Input;
using WpfAgentInspector.Agent.Diagnostics;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed partial class SessionCommandTests(WpfHost host)
{
    [Fact]
    public async Task Ready_WithTheSampleWindowShown_CountsItsVisibleRoots()
    {
        var reply = await host.TextAsync("ready");

        Assert.Matches(@"^ready roots=[1-9]\d*$", reply);
    }

    [Fact]
    public async Task GetXaml_OfAnElementBuiltInCode_SaysItsSourceIsUnknownAndHowToGetIt()
    {
        var reply = await host.TextAsync("get_xaml", ("element", "#NameBox"));
        var failed = await host.TextAsync("get_xaml", ("element", "#SaveButton"));

        Assert.Equal("source: unknown - start the app with launch, which records XAML positions, and build it in Debug", reply.Split('\n')[1]);
        Assert.DoesNotContain("source:", failed, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SetFocus_OnTheNameBox_MovesKeyboardFocusToIt()
    {
        var reply = await host.TextAsync("set_focus", ("element", "#NameBox"), ("activate", "true"));

        Assert.StartsWith("focus: e", reply, StringComparison.Ordinal);
        Assert.Contains("TextBox #NameBox", reply, StringComparison.Ordinal);
        Assert.Equal("NameBox", await host.RunAsync(static () => (Keyboard.FocusedElement as System.Windows.FrameworkElement)?.Name));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Interact_WhoseHandlerShowsAModalMessageBox_AnswersAtOnceThatADialogIsOpen(bool owned)
    {
        var window = await host.RunAsync(() =>
        {
            var box = new System.Windows.Controls.CheckBox { Name = "ModalBox", Content = "modal" };
            var shown = new System.Windows.Window { Name = "ModalWindow", Width = 200, Height = 100, ShowActivated = false, Content = box };

            box.Checked += (_, _) => _ = owned ? System.Windows.MessageBox.Show(shown, "Blocking?", "Integration modal") : System.Windows.MessageBox.Show("Blocking?", "Integration modal");
            shown.Show();

            return shown;
        });

        try
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var reply = await host.TextAsync("interact", ("element", "#ModalBox"), ("action", "toggle"));

            Assert.True(clock.Elapsed < TimeSpan.FromSeconds(5), "interact waited out its deadline behind the modal dialog");
            Assert.Equal("toggle #ModalBox sent - the app opened a modal dialog and waits for it to close\nnext: call dialogs to read and answer it", reply);
        }
        finally
        {
            CloseOwnDialogs();
            await host.RunAsync(() => { window.Close(); return true; });
        }
    }

    [Fact]
    public async Task Interact_CloseWhoseClosingHandlerShowsAMessageBox_AnswersThatADialogIsOpen()
    {
        var window = await host.RunAsync(static () =>
        {
            var shown = new System.Windows.Window { Name = "AskingWindow", Width = 200, Height = 100, ShowActivated = false };

            shown.Closing += (_, _) => System.Windows.MessageBox.Show(shown, "Save?", "Integration closing");
            shown.Show();

            return shown;
        });

        try
        {
            var reply = await host.TextAsync("interact", ("element", "#AskingWindow"), ("action", "close"));

            Assert.StartsWith("close e", reply, StringComparison.Ordinal);
            Assert.Contains("\nstill closing - a prompt or a slow Closing handler holds it", reply, StringComparison.Ordinal);
            Assert.EndsWith("\nthe app opened a modal dialog - call dialogs to read and answer it", reply, StringComparison.Ordinal);
        }
        finally
        {
            CloseOwnDialogs();
            await host.RunAsync(() => window.IsVisible, System.Windows.Threading.DispatcherPriority.ContextIdle);
        }
    }

    private static void CloseOwnDialogs()
    {
        foreach (var thread in System.Diagnostics.Process.GetCurrentProcess().Threads.Cast<System.Diagnostics.ProcessThread>().Select(static thread => thread.Id))
            _ = EnumThreadWindows((uint)thread, static (window, _) => !IsDialog(window) || PostMessage(window, 0x0010, 0, 0) || true, 0);
    }

    [System.Runtime.InteropServices.LibraryImport("user32.dll")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool EnumThreadWindows(uint thread, WindowVisitor visitor, nint parameter);

    private delegate bool WindowVisitor(nint window, nint parameter);

    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    private static partial bool PostMessage(nint window, uint message, nint wParam, nint lParam);

    [Fact]
    public async Task Shutdown_AnswersThatTheAppKeepsRunningAndStopsTheAgentServices()
    {
        try
        {
            var reply = await host.TextAsync("shutdown");

            Assert.Matches(@"^agent stopped listening in pid \d+ - the app keeps running; attach again to restart it$", reply);
            Assert.True(await TraceLogUninstalledAsync(), "shutdown did not stop the agent's trace listener");
        }
        finally
        {
            TraceLog.Install();
        }
    }

    [Fact]
    public async Task Shutdown_UndoesTheEmulatedSize_TheForcedState_AndTheWatches()
    {
        var button = new TaskCompletionSource<System.Windows.Controls.Button>(TaskCreationOptions.RunContinuationsAsynchronously);
        var window = await host.ShowAsync("LeftBehind", () =>
        {
            var forced = new System.Windows.Controls.Button { Name = "LeftDisabled", Content = "mine" };

            button.SetResult(forced);

            return forced;
        });

        try
        {
            await host.TextAsync("emulate", ("element", "#LeftBehind"), ("width", "600"));
            await host.TextAsync("force_state", ("element", "#LeftDisabled"), ("state", "disabled"));
            await host.TextAsync("watch_property", ("action", "start"), ("element", "#LeftDisabled"), ("name", "Content"));

            var forced = await button.Task;
            var during = await host.RunAsync(() => (window.ActualWidth, forced.IsEnabled));

            await host.TextAsync("shutdown");
            await TraceLogUninstalledAsync();

            var after = await RestoredAsync(() => (window.ActualWidth, forced.IsEnabled), (420, true));

            Assert.Equal((600, false), during);
            Assert.Equal((420, true), after);
            Assert.Empty(PropertyWatches.Matching(null, null));
        }
        finally
        {
            TraceLog.Install();
            await host.CloseAsync(window);
        }
    }

    private async Task<T> RestoredAsync<T>(Func<T> read, T expected)
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        var now = await host.RunAsync(read);

        while (!EqualityComparer<T>.Default.Equals(now, expected) && DateTime.UtcNow < deadline)
        {
            await Task.Delay(50, TestContext.Current.CancellationToken);
            now = await host.RunAsync(read);
        }

        return now;
    }

    private static bool AgentListensToBindingTraces() =>
        System.Diagnostics.PresentationTraceSources.DataBindingSource.Listeners.Cast<System.Diagnostics.TraceListener>().Any(static listener => listener.GetType().Name is "RingListener");

    private static async Task<bool> TraceLogUninstalledAsync()
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);

        while (AgentListensToBindingTraces() && DateTime.UtcNow < deadline)
            await Task.Delay(50, TestContext.Current.CancellationToken);

        return !AgentListensToBindingTraces();
    }

    private static bool IsDialog(nint window)
    {
        unsafe
        {
            var name = stackalloc char[16];
            var length = GetClassName(window, name, 16);

            return new string(name, 0, length) == "#32770";
        }
    }

    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "GetClassNameW")]
    private static unsafe partial int GetClassName(nint window, char* name, int capacity);
}
