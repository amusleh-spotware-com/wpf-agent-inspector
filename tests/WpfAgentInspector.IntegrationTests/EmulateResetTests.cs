using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Windows.Controls;
using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class EmulateResetTests(WpfHost host) : IAsyncLifetime
{
    private const string Busy = "the UI thread did not answer within 10 s - it is blocked, busy or showing a modal loop";
    private const string Complete = "reset, every emulated value is back to its original: e";

    private readonly TimeSpan deadline = Ui.Deadline;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync()
    {
        Ui.Deadline = deadline;
        await ResetAsync();
    }

    [Fact]
    public async Task AHungUiThread_IsNamed_TheRestIsRestored_AndASecondResetFinishes()
    {
        await using var second = await SecondUiThread.ShowAsync("HungWindow");
        var culture = await host.RunAsync(static () => CultureInfo.CurrentUICulture.Name);
        await WidenAsync("#HungWindow");
        await WidenAsync("#HostWindow");
        await host.TextAsync("emulate", ("culture", "de-DE"));
        await second.HangAsync();
        Ui.Deadline = TimeSpan.FromMilliseconds(300);
        var partial = await ResetAsync();
        var (ActualWidth, Name) = await host.RunAsync(() => (host.Window.ActualWidth, CultureInfo.CurrentUICulture.Name));
        second.Release();
        Ui.Deadline = deadline;
        var kept = await host.TextAsync("emulate");
        var rest = await ResetAsync();

        Assert.Matches(@"^ERROR OperationFailed: 2 emulated part\(s\) may still be emulated\n  not restored: culture on UI thread \d+ - " + Busy + @"\n  not restored: e\d+ Window #HungWindow - " + Busy + @"\n  restored: culture on UI thread \d+\n  restored: e\d+ Window #HostWindow\nremedy: close the modal dialog, or fix what blocks that UI thread or throws, then call emulate reset=true again; the original values are kept$", partial);
        Assert.Equal(640, ActualWidth, 1.0);
        Assert.Equal(culture, Name);
        Assert.Matches(@"^e\d+ Window #HungWindow .*: size \(was 420x220\)\nculture de-DE ", kept);
        Assert.StartsWith(Complete, rest, StringComparison.Ordinal);
        Assert.Equal(420, await second.WidthAsync(), 1.0);
        Assert.Equal("nothing is emulated", await host.TextAsync("emulate"));
    }

    [Fact]
    public async Task SeveralHungUiThreads_CostOneDeadline_NotOneEach()
    {
        await using var first = await SecondUiThread.ShowAsync("HungOne");
        await using var second = await SecondUiThread.ShowAsync("HungTwo");
        await using var third = await SecondUiThread.ShowAsync("HungThree");
        await WidenAsync("#HungOne");
        await WidenAsync("#HungTwo");
        await WidenAsync("#HungThree");
        await Task.WhenAll(first.HangAsync(), second.HangAsync(), third.HangAsync());
        Ui.Deadline = TimeSpan.FromSeconds(1);
        var started = Stopwatch.GetTimestamp();
        var partial = await ResetAsync();
        var elapsed = Stopwatch.GetElapsedTime(started);

        Assert.StartsWith("ERROR OperationFailed: 3 emulated part(s) may still be emulated\n", partial, StringComparison.Ordinal);
        Assert.InRange(elapsed.TotalSeconds, 0.9, 1.9);
    }

    [Fact]
    public async Task ARestoreThatThrows_IsNamedWithItsError_AndTheNextWindowIsRestored()
    {
        var block = await host.RunAsync(static () => new TextBlock { Text = "Hello" });
        await using var throwing = await TemporaryWindow.ShowAsync(host, "ThrowingWindow", () => block);
        await host.TextAsync("emulate", ("element", "#ThrowingWindow"), ("text", "2"));
        await WidenAsync("#HostWindow");
        await host.RunAsync(() => Listen(block, static (descriptor, target) => descriptor.AddValueChanged(target, Throw)));
        var partial = await host.TextAsync("emulate", ("element", "#HostWindow"), ("reset", "true"), ("height", "400"));
        await host.RunAsync(() => Listen(block, static (descriptor, target) => descriptor.RemoveValueChanged(target, Throw)));
        var size = await host.RunAsync(() => host.Window.RenderSize);
        var rest = await ResetAsync();

        Assert.Matches(@"^ERROR OperationFailed: 1 emulated part\(s\) may still be emulated; the new settings were not applied\n  not restored: e\d+ Window #ThrowingWindow - InvalidOperationException: the app's handler threw.*\n  restored: e\d+ Window #HostWindow\nremedy: ", partial);
        Assert.Equal(640, size.Width, 1.0);
        Assert.Equal(480, size.Height, 1.0);
        Assert.StartsWith(Complete, rest, StringComparison.Ordinal);
        Assert.Equal("Hello", await host.RunAsync(() => block.Text));
    }

    [Fact]
    public async Task ALayoutThatThrowsAfterTheRestore_IsANote_NotAWindowThatIsStillEmulated()
    {
        var block = await host.RunAsync(static () => new TextBlock { Text = "Hello", HorizontalAlignment = System.Windows.HorizontalAlignment.Left });
        await using var throwing = await TemporaryWindow.ShowAsync(host, "LayoutWindow", () => block);
        await host.TextAsync("emulate", ("element", "#LayoutWindow"), ("text", "2"));
        await host.RunAsync(() => ThrowsOnce(block));
        var reset = await ResetAsync();

        Assert.StartsWith(Complete, reset, StringComparison.Ordinal);
        Assert.Matches(@"\nnote: e\d+ Window #LayoutWindow has its original values back, but its layout pass failed: InvalidOperationException: the app's handler threw", reset);
        Assert.Equal("Hello", await host.RunAsync(() => block.Text));
        Assert.Equal("nothing is emulated", await ResetAsync());
    }

    [Fact]
    public async Task ATextThatThrowsWhileItIsLengthened_IsStillRestored()
    {
        var block = await host.RunAsync(static () => new TextBlock { Text = "Hello" });
        await using var throwing = await TemporaryWindow.ShowAsync(host, "LengthenedWindow", () => block);
        await host.RunAsync(() => Listen(block, static (descriptor, target) => descriptor.AddValueChanged(target, Throw)));
        var refused = await host.TextAsync("emulate", ("element", "#LengthenedWindow"), ("text", "2"));
        await host.RunAsync(() => Listen(block, static (descriptor, target) => descriptor.RemoveValueChanged(target, Throw)));
        var reset = await ResetAsync();

        Assert.StartsWith("ERROR ", refused, StringComparison.Ordinal);
        Assert.StartsWith(Complete, reset, StringComparison.Ordinal);
        Assert.Equal("Hello", await host.RunAsync(() => block.Text));
    }

    private static bool ThrowsOnce(TextBlock block)
    {
        block.SizeChanged += ThrowOnSize;

        return true;
    }

    private static void ThrowOnSize(object sender, System.Windows.SizeChangedEventArgs arguments)
    {
        ((TextBlock)sender).SizeChanged -= ThrowOnSize;

        throw new InvalidOperationException("the app's handler threw");
    }

    [Fact]
    public async Task AWindowClosedMeanwhile_IsNoFailure_EvenWhenItsUiThreadHangs()
    {
        await using var second = await SecondUiThread.ShowAsync("ClosedWindow");
        await WidenAsync("#ClosedWindow");
        await WidenAsync("#HostWindow");
        await second.CloseAsync();
        await second.HangAsync();
        Ui.Deadline = TimeSpan.FromMilliseconds(300);
        var reset = await ResetAsync();

        Assert.StartsWith(Complete, reset, StringComparison.Ordinal);
        Assert.Equal(640, await host.RunAsync(() => host.Window.ActualWidth), 1.0);
    }

    [Fact]
    public async Task StoppingTheAgent_WithAHungUiThread_StillRestoresTheOthers()
    {
        await using var second = await SecondUiThread.ShowAsync("HungAtStop");
        await WidenAsync("#HungAtStop");
        await WidenAsync("#HostWindow");
        await second.HangAsync();
        Ui.Deadline = TimeSpan.FromMilliseconds(300);
        await Emulation.ReleaseAsync();

        Assert.Equal(640, await host.RunAsync(() => host.Window.ActualWidth), 1.0);
    }

    private static bool Listen(TextBlock block, Action<DependencyPropertyDescriptor, TextBlock> change)
    {
        change(DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock)), block);

        return true;
    }

    private static void Throw(object? sender, EventArgs arguments) => throw new InvalidOperationException("the app's handler threw");

    private Task<string> WidenAsync(string window) => host.TextAsync("emulate", ("element", window), ("width", "500"));

    private Task<string> ResetAsync() => host.TextAsync("emulate", ("reset", "true"));
}
