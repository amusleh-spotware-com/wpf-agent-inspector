using WpfAgentInspector.Agent.Hosting;
using WpfAgentInspector.Agent.Inspection;

namespace WpfAgentInspector.Agent.Commands;

internal static class ScreenshotComparison
{
    public static async Task<CommandResult> RunAsync(object target, string path, CancellationToken cancellationToken)
    {
        var baseline = await BaselinePicture.LoadAsync(path, cancellationToken).ConfigureAwait(false);
        var live = await Ui.OnAsync(target, () => LivePicture.Like(baseline, target), cancellationToken).ConfigureAwait(false);
        var outcome = await ImagingThread.RunAsync(() => Compared(baseline, live), cancellationToken).ConfigureAwait(false);

        if (outcome.Report.Same)
            return CommandResult.Of(outcome.Report.Text([]));

        var areas = outcome.Report.Listed.Select(live.Dips).ToList();
        var owners = await Ui.OnAsync(target, () => AreaOwners.Of(target, live.Subject, areas), cancellationToken).ConfigureAwait(false);

        return new CommandResult(outcome.Report.Text(owners), outcome.Png);
    }

    private static Outcome Compared(BaselinePicture baseline, LivePicture live)
    {
        var current = PixelBuffer.Of(live.Bitmap);
        var difference = PixelDifference.Between(baseline.Buffer, current);
        var report = new ComparisonReport(baseline.Buffer.Size, current.Size, live.Scale, difference);

        return new Outcome(report, report.Same ? null : Outlined(current, difference, live.Bitmap.DpiX));
    }

    private static byte[] Outlined(PixelBuffer picture, PixelDifference difference, double dpi)
    {
        foreach (var area in difference.Areas)
            AreaOutline.Draw(picture, area);

        return Capture.Encode(picture.ToBitmap(dpi));
    }

    private sealed record Outcome(ComparisonReport Report, byte[]? Png);
}
