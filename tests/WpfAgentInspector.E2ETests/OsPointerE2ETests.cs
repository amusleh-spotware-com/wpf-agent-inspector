using System.Runtime.InteropServices;
using System.Text.RegularExpressions;

namespace WpfAgentInspector.E2ETests;

[Collection(nameof(AppsCollection))]
public sealed partial class OsPointerE2ETests(AppsFixture apps)
{
    private static bool IsOnCi { get; } = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") is "true";

    [Fact]
    public async Task SendInput_InOsMode_MovesTheRealMouse_ActsAndPutsTheCursorBack()
    {
        Assert.SkipUnless(IsOnCi, "it takes over the real mouse, so it runs on the CI desktop only");

        var app = AppsFixture.Pid(await apps.CallAsync("launch", Args.Of(("path", Repository.Sample("Net11")))));

        try
        {
            var slider = await CallAsync(app, "get_tree", ("element", "#VolumeSlider"), ("parts", true));
            var before = Cursor();
            var clicked = await CallAsync(app, "send_input", ("element", "#AgreeBox"), ("click", "left"), ("mode", "os"));
            var dragged = await CallAsync(app, "send_input", ("element", Thumb.Match(slider).Groups[1].Value), ("dragTo", "40,0"), ("mode", "os"));
            var wheeled = await CallAsync(app, "send_input", ("element", "#ItemsList"), ("wheel", -1), ("mode", "os"));
            var opened = await CallAsync(app, "send_input", ("element", "#ItemsList"), ("click", "right"), ("mode", "os"));
            var volume = await CallAsync(app, "get_property", ("element", "#VolumeSlider"), ("name", "Value"));

            Assert.Matches(@"^left-clicked screen \(-?\d+,-?\d+\) \(os\)\n", clicked);
            Assert.Contains("\nstate: toggle=", clicked, StringComparison.Ordinal);
            Assert.StartsWith("dragged screen (", dragged, StringComparison.Ordinal);
            Assert.True(double.Parse(Value.Match(volume).Groups[1].Value, CultureInfo.InvariantCulture) > 25, dragged + "\n" + volume);
            Assert.StartsWith("wheel -1 at screen (", wheeled, StringComparison.Ordinal);
            Assert.Matches(@"\nopened: e\d+ PopupRoot ", opened);
            Assert.Equal(before, Cursor());
        }
        finally
        {
            AppsFixture.KillQuietly(app);
        }
    }

    private Task<string> CallAsync(int app, string tool, params (string Name, object? Value)[] arguments) =>
        apps.CallAsync(tool, Args.Of([("app", app.ToString(CultureInfo.InvariantCulture)), .. arguments]));

    private static ScreenPoint Cursor()
    {
        Assert.True(GetCursorPos(out var point), "the session has no desktop whose cursor can be read");

        return point;
    }

    [GeneratedRegex(@"(e\d+) Thumb\b")]
    private static partial Regex Thumb { get; }

    [GeneratedRegex(@"\nvalue: ([\d.]+)")]
    private static partial Regex Value { get; }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out ScreenPoint point);

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct ScreenPoint(int X, int Y);
}
