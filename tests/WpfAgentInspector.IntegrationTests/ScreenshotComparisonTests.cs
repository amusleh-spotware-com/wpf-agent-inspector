using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace WpfAgentInspector.IntegrationTests;

[Collection(nameof(WpfCollection))]
public sealed class ScreenshotComparisonTests(WpfHost host) : IAsyncLifetime
{
    private readonly string baseline = Path.Combine(Path.GetTempPath(), "wpf-agent-inspector-" + Guid.NewGuid().ToString("N") + ".png");
    private Window window = null!;
    private Canvas canvas = null!;
    private Border border = null!;
    private double scale;

    public async ValueTask InitializeAsync()
    {
        scale = await host.RunAsync(Open);
        await host.RunAsync(static () => true, DispatcherPriority.ContextIdle);
    }

    public async ValueTask DisposeAsync()
    {
        await host.RunAsync(() =>
        {
            window.Close();

            return true;
        });
        File.Delete(baseline);
    }

    [Fact]
    public async Task Compare_WithNothingChanged_AnswersSameAndNoPicture()
    {
        await SaveBaselineAsync();

        var reply = await host.SendAsync("screenshot", ("element", "#CompareCanvas"), ("compare", baseline));

        Assert.Equal(Invariant($"same: 0 of {Pixels(200) * Pixels(100)} pixels differ"), reply.Text);
        Assert.Null(reply.Binary);
    }

    [Fact]
    public async Task Compare_AfterABorderChangedColour_NamesTheBorderAndItsPixels()
    {
        await SaveBaselineAsync();
        await host.RunAsync(() => border.Background = Brushes.Red);

        var reply = await host.SendAsync("screenshot", ("element", "#CompareCanvas"), ("compare", baseline));
        var (side, offset) = (Pixels(40), Pixels(20));

        Assert.StartsWith(Invariant($"changed: 8.00% ({side * side} of {Pixels(200) * Pixels(100)} pixels) in 1 area\n{offset},{offset} {side}x{side}  e"), reply.Text, StringComparison.Ordinal);
        Assert.EndsWith(" Border #CompareBorder 40x40", reply.Text, StringComparison.Ordinal);
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], reply.Binary!.AsSpan(0, 4).ToArray());
    }

    [Fact]
    public async Task Compare_WithAScaledDownBaseline_DrawsTheLivePictureAtItsScale()
    {
        await SaveBaselineAsync(("maxSize", "100"));

        var text = await host.TextAsync("screenshot", ("element", "#CompareCanvas"), ("compare", baseline));

        Assert.StartsWith("same: 0 of 5000 pixels differ\nlive picture drawn at ", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Compare_AfterTheElementGrew_AnswersBothSizesAndComparesTheCommonPart()
    {
        await SaveBaselineAsync();
        await host.RunAsync(() =>
        {
            canvas.Width = 240;
            canvas.UpdateLayout();

            return true;
        });

        var text = await host.TextAsync("screenshot", ("element", "#CompareCanvas"), ("compare", baseline));
        var before = Invariant($"{Pixels(200)}x{Pixels(100)}");

        Assert.Equal(Invariant($"size changed: {before} -> {Pixels(240)}x{Pixels(100)} px, compared the common {before} px at the top left\nsame: 0 of {Pixels(200) * Pixels(100)} pixels differ"), text);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Compare_WithAMissingOrBrokenFile_SaysHowToSaveABaseline(bool exists)
    {
        if (exists)
            await File.WriteAllTextAsync(baseline, "not a picture", TestContext.Current.CancellationToken);

        var reply = await host.SendAsync("screenshot", ("element", "#CompareCanvas"), ("compare", baseline));

        Assert.False(reply.Succeeded);
        Assert.StartsWith("ERROR InvalidArgument: compare='" + baseline + "' cannot be read as a picture", reply.Text, StringComparison.Ordinal);
        Assert.Contains("remedy: save the baseline first with screenshot path=", reply.Text, StringComparison.Ordinal);
    }

    private static string Invariant(FormattableString text) => FormattableString.Invariant(text);

    private int Pixels(double dips) => (int)Math.Round(dips * scale);

    private double Open()
    {
        border = new Border { Name = "CompareBorder", Width = 40, Height = 40, Background = Brushes.Blue };
        canvas = new Canvas { Name = "CompareCanvas", Width = 200, Height = 100, Background = Brushes.White };
        window = new Window { Title = "Compare", Width = 400, Height = 240, Left = 60, Top = 60, ShowActivated = false, Content = canvas };
        Canvas.SetLeft(border, 20);
        Canvas.SetTop(border, 20);
        canvas.Children.Add(border);
        window.Show();

        return VisualTreeHelper.GetDpi(canvas).DpiScaleX;
    }

    private async Task SaveBaselineAsync(params (string Name, string Value)[] arguments)
    {
        var reply = await host.SendAsync("screenshot", [("element", "#CompareCanvas"), .. arguments]);

        await File.WriteAllBytesAsync(baseline, reply.Binary!, TestContext.Current.CancellationToken);
    }
}
