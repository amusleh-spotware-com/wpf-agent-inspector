using System.Runtime.InteropServices;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed class EmulateResetE2ETests(AppsFixture apps)
{
    [Fact]
    public async Task Reset_WhileOneUiThreadHangs_RestoresTheMainWindow_AndFinishesOnceItAnswers()
    {
        var app = AppsFixture.Pid(await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11")), ("args", new[] { "--second" }), ("waitFor", "SecondWindow"))));

        try
        {
            await CallAsync(app, "emulate", ("element", "SecondWindow"), ("width", 500));
            await CallAsync(app, "emulate", ("width", 700));
            var partial = await ResetWhileHungAsync(app);
            var between = await CallAsync(app, "app_info");
            var rest = await CallAsync(app, "emulate", ("reset", true));
            var after = await CallAsync(app, "app_info");

            Assert.Matches(@"^ERROR OperationFailed: 1 emulated part\(s\) may still be emulated\n  not restored: e\d+ SecondWindow - the UI thread did not answer within 10 s - .*\n  restored: e\d+ MainWindow #Root\nremedy: ", partial);
            Assert.Matches(@"\ne\d+ MainWindow #Root .* 820x640", between);
            Assert.Contains("SecondWindow \"Second window\" 500x200", between, StringComparison.Ordinal);
            Assert.StartsWith("reset, every emulated value is back to its original: e", rest, StringComparison.Ordinal);
            Assert.Contains("SecondWindow \"Second window\" 360x200", after, StringComparison.Ordinal);
        }
        finally
        {
            AppsFixture.KillQuietly(app);
        }
    }

    private async Task<string> ResetWhileHungAsync(int app)
    {
        using var hung = SuspendedThread.OfWindow(app, "Second window");

        return await CallAsync(app, "emulate", ("reset", true));
    }

    private Task<string> CallAsync(int app, string tool, params (string Name, object? Value)[] arguments) =>
        apps.CallAsync(tool, Args.Of([("app", app.ToString(CultureInfo.InvariantCulture)), .. arguments]));
}

internal sealed partial class SuspendedThread : IDisposable
{
    private const uint SuspendResume = 0x0002;

    private readonly nint thread;

    private SuspendedThread(nint thread) => this.thread = thread;

    public static SuspendedThread OfWindow(int processId, string title)
    {
        for (var window = FindWindowEx(0, 0, null, title); window is not 0; window = FindWindowEx(0, window, null, title))
        {
            var threadId = GetWindowThreadProcessId(window, out var owner);

            if (owner == processId)
                return Suspend(OpenThread(SuspendResume, false, threadId));
        }

        throw new InvalidOperationException("the app shows no window '" + title + "'");
    }

    public void Dispose()
    {
        _ = ResumeThread(thread);
        CloseHandle(thread);
    }

    private static SuspendedThread Suspend(nint thread)
    {
        Assert.NotEqual(uint.MaxValue, SuspendThread(thread));

        return new SuspendedThread(thread);
    }

    [LibraryImport("user32.dll", EntryPoint = "FindWindowExW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint FindWindowEx(nint parent, nint previous, string? className, string title);

    [LibraryImport("user32.dll")]
    private static partial uint GetWindowThreadProcessId(nint window, out int processId);

    [LibraryImport("kernel32.dll")]
    private static partial nint OpenThread(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, uint threadId);

    [LibraryImport("kernel32.dll")]
    private static partial uint SuspendThread(nint thread);

    [LibraryImport("kernel32.dll")]
    private static partial uint ResumeThread(nint thread);

    [LibraryImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(nint handle);
}
